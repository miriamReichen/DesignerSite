using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace DesignerSite.Images;

public class LeonardoOptions
{
    /// <summary>API key from app.leonardo.ai/api-access. Keep it in user-secrets or an environment variable.</summary>
    public string? ApiKey { get; set; }
    public string ModelId { get; set; } = "7b592283-e8a7-4c5a-9ba6-d18c31f258b9";
    public int Width { get; set; } = 1024;
    public int Height { get; set; } = 1024;
    public int MaxWaitSeconds { get; set; } = 120;
}

/// <summary>Image generation through the Leonardo.Ai REST API (paid API credits, no per-IP rate gap).</summary>
public sealed class LeonardoImageGenerator : IImageGenerator
{
    private const string BaseUrl = "https://cloud.leonardo.ai/api/rest/v1";
    private readonly HttpClient _http;
    private readonly LeonardoOptions _opt;

    public LeonardoImageGenerator(HttpClient http, IOptions<LeonardoOptions> opt)
    {
        _http = http;
        _opt = opt.Value;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<(byte[] Bytes, string Extension)> GenerateAsync(string prompt, int seed, CancellationToken ct)
    {
        try
        {
            var id = await StartAsync(prompt, seed, ct);
            var url = await WaitForImageAsync(id, ct);
            return await DownloadAsync(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new ImageGenerationException("שירות התמונות לא זמין כרגע", null, ex);
        }
    }

    private async Task<string> StartAsync(string prompt, int seed, CancellationToken ct)
    {
        var body = new
        {
            prompt,
            modelId = _opt.ModelId,
            width = _opt.Width,
            height = _opt.Height,
            num_images = 1,
            alchemy = false,
            seed
        };
        using var resp = await _http.PostAsJsonAsync($"{BaseUrl}/generations", body, ct);
        await EnsureSuccessAsync(resp, ct);
        var json = await resp.Content.ReadFromJsonAsync<StartResponse>(cancellationToken: ct);
        return json?.Job?.GenerationId ?? throw new ImageGenerationException("שירות התמונות החזיר תגובה לא צפויה");
    }

    private async Task<string> WaitForImageAsync(string id, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(_opt.MaxWaitSeconds);
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
            using var resp = await _http.GetAsync($"{BaseUrl}/generations/{id}", ct);
            await EnsureSuccessAsync(resp, ct);
            var gen = (await resp.Content.ReadFromJsonAsync<StatusResponse>(cancellationToken: ct))?.Generation;
            if (gen is null) continue;
            if (string.Equals(gen.Status, "FAILED", StringComparison.OrdinalIgnoreCase))
                throw new ImageGenerationException("יצירת התמונה נכשלה (ייתכן שהתיאור נחסם בסינון)");
            if (string.Equals(gen.Status, "COMPLETE", StringComparison.OrdinalIgnoreCase) && gen.Images?.FirstOrDefault()?.Url is { } url)
                return url;
        }
        throw new ImageGenerationException("יצירת התמונה לקחה יותר מדי זמן");
    }

    private async Task<(byte[] Bytes, string Extension)> DownloadAsync(string url, CancellationToken ct)
    {
        // Only follow image links from Leonardo's own CDN.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host == "leonardo.ai" || uri.Host.EndsWith(".leonardo.ai", StringComparison.OrdinalIgnoreCase)))
            throw new ImageGenerationException("שירות התמונות החזיר כתובת לא צפויה");

        // The CDN link is public, so the API key must not be sent with it.
        using var req = new HttpRequestMessage(HttpMethod.Get, uri);
        using var resp = await new HttpClient().SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) throw new ImageGenerationException($"הורדת התמונה נכשלה ({(int)resp.StatusCode})");
        var type = resp.Content.Headers.ContentType?.MediaType ?? "";
        if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new ImageGenerationException("שירות התמונות החזיר תגובה לא צפויה");
        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        var ext = type.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png"
                : type.Contains("webp", StringComparison.OrdinalIgnoreCase) ? ".webp" : ".jpg";
        return (bytes, ext);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;
        if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            throw new ImageGenerationException("שירות התמונות עמוס, מנסים שוב", resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(30));
        if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new ImageGenerationException("מפתח ה-API של Leonardo לא תקין או שחסרים קרדיטים");
        var detail = await resp.Content.ReadAsStringAsync(ct);
        throw new ImageGenerationException($"שירות התמונות החזיר שגיאה ({(int)resp.StatusCode}): {Truncate(detail)}");
    }

    private static string Truncate(string s) => s.Length <= 200 ? s : s[..200];

    private sealed class StartResponse
    {
        [JsonPropertyName("sdGenerationJob")] public JobInfo? Job { get; set; }
    }
    private sealed class JobInfo
    {
        [JsonPropertyName("generationId")] public string? GenerationId { get; set; }
    }
    private sealed class StatusResponse
    {
        [JsonPropertyName("generations_by_pk")] public Generation? Generation { get; set; }
    }
    private sealed class Generation
    {
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("generated_images")] public List<GeneratedImage>? Images { get; set; }
    }
    private sealed class GeneratedImage
    {
        [JsonPropertyName("url")] public string? Url { get; set; }
    }
}
