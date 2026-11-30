using System.Collections.Concurrent;
using System.Threading.Channels;
using DesignerSite.Storage;

namespace DesignerSite.Images;

public class ImageQueueOptions
{
    /// <summary>Minimum gap between two calls to the image service (free tier: 45 seconds).</summary>
    public int MinSecondsBetweenRequests { get; set; } = 45;
    public int MaxQueueLength { get; set; } = 20;
    public int MaxRetries { get; set; } = 2;
}

public class ImageJob
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Description { get; init; } = "";
    public string Status { get; set; } = "queued"; // queued | processing | done | failed
    public string? ImageUrl { get; set; }
    public string? Error { get; set; }
    public List<Work> Similar { get; set; } = new();
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public long Order { get; set; }
}

public record JobView(string Id, string Status, int Position, string? ImageUrl, string? Error, IReadOnlyList<Work> Similar);

public sealed class ImageJobQueue
{
    private readonly Channel<ImageJob> _channel;
    private readonly ConcurrentDictionary<string, ImageJob> _jobs = new();
    private readonly ImageQueueOptions _opt;
    private long _counter;

    public ImageJobQueue(Microsoft.Extensions.Options.IOptions<ImageQueueOptions> opt)
    {
        _opt = opt.Value;
        _channel = Channel.CreateUnbounded<ImageJob>();
    }

    public ChannelReader<ImageJob> Reader => _channel.Reader;

    public ImageJob? Enqueue(string description)
    {
        var waiting = _jobs.Values.Count(j => j.Status is "queued" or "processing");
        if (waiting >= _opt.MaxQueueLength) return null;
        var job = new ImageJob { Description = description, Order = Interlocked.Increment(ref _counter) };
        _jobs[job.Id] = job;
        _channel.Writer.TryWrite(job);
        return job;
    }

    public JobView? Get(string id)
    {
        if (!_jobs.TryGetValue(id, out var j)) return null;
        var pos = j.Status == "queued"
            ? _jobs.Values.Count(x => x.Status is "queued" or "processing" && x.Order <= j.Order)
            : 0;
        return new JobView(j.Id, j.Status, pos, j.ImageUrl, j.Error, j.Similar);
    }

    public void Cleanup(TimeSpan maxAge)
    {
        var limit = DateTime.UtcNow - maxAge;
        foreach (var kv in _jobs)
            if (kv.Value.CreatedAt < limit && kv.Value.Status is "done" or "failed")
                _jobs.TryRemove(kv.Key, out _);
    }
}

public sealed class ImageWorker : BackgroundService
{
    private readonly ImageJobQueue _queue;
    private readonly IImageGenerator _gen;
    private readonly ContentStores _stores;
    private readonly ImageQueueOptions _opt;
    private readonly ILogger<ImageWorker> _log;

    public ImageWorker(ImageJobQueue queue, IImageGenerator gen, ContentStores stores,
        Microsoft.Extensions.Options.IOptions<ImageQueueOptions> opt, ILogger<ImageWorker> log)
    {
        _queue = queue; _gen = gen; _stores = stores; _opt = opt.Value; _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var gap = TimeSpan.FromSeconds(_opt.MinSecondsBetweenRequests);
        var lastCall = DateTime.MinValue;

        await foreach (var job in _queue.Reader.ReadAllAsync(ct))
        {
            try
            {
                job.Status = "processing";
                var profile = await _stores.Profile.ReadAsync(ct);
                var categories = await _stores.Categories.ReadAsync(ct);
                var prompt = PromptBuilder.Build(job.Description, profile, categories);
                var seed = PromptBuilder.StableSeed(job.Description);

                for (var attempt = 0; ; attempt++)
                {
                    var wait = lastCall + gap - DateTime.UtcNow;
                    if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                    lastCall = DateTime.UtcNow;
                    try
                    {
                        var (bytes, ext) = await _gen.GenerateAsync(prompt, seed, ct);
                        var name = $"{job.Id}{ext}";
                        await File.WriteAllBytesAsync(Path.Combine(_stores.GeneratedDir, name), bytes, ct);
                        job.ImageUrl = "/uploads/generated/" + name;
                        break;
                    }
                    catch (ImageGenerationException ex) when (attempt < _opt.MaxRetries)
                    {
                        _log.LogWarning(ex, "Image generation failed, retrying");
                        if (ex.RetryAfter is { } ra) lastCall = DateTime.UtcNow + ra - gap;
                    }
                }

                var cat = PromptBuilder.DetectCategory(job.Description, categories);
                var works = await _stores.Works.ReadAsync(ct);
                job.Similar = works
                    .Select(w => (Work: w, Score:
                        (cat != null && w.CategoryId == cat.Id ? 3 : 0) +
                        w.Tags.Count(t => job.Description.Contains(t, StringComparison.Ordinal))))
                    .OrderByDescending(x => x.Score).ThenByDescending(x => x.Work.CreatedAt)
                    .Take(3).Select(x => x.Work).ToList();
                job.Status = "done";
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                _log.LogError(ex, "Image job {Id} failed", job.Id);
                job.Status = "failed";
                job.Error = ex is ImageGenerationException ? ex.Message : "אירעה שגיאה ביצירת ההדמיה";
            }
            _queue.Cleanup(TimeSpan.FromHours(1));
        }
    }
}
