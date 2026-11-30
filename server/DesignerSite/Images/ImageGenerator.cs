using System.Net;

namespace DesignerSite.Images;

public interface IImageGenerator
{
    /// <summary>Returns image bytes and the file extension (including the dot).</summary>
    Task<(byte[] Bytes, string Extension)> GenerateAsync(string prompt, int seed, CancellationToken ct);
}

public class ImageGenerationException : Exception
{
    public TimeSpan? RetryAfter { get; }
    public ImageGenerationException(string message, TimeSpan? retryAfter = null, Exception? inner = null)
        : base(message, inner) => RetryAfter = retryAfter;
}

/// <summary>Free image generation through the public Pollinations endpoint (no key, rate limited).</summary>
public sealed class PollinationsImageGenerator : IImageGenerator
{
    private readonly HttpClient _http;
    public PollinationsImageGenerator(HttpClient http) => _http = http;

    public async Task<(byte[] Bytes, string Extension)> GenerateAsync(string prompt, int seed, CancellationToken ct)
    {
        var url = $"https://image.pollinations.ai/prompt/{Uri.EscapeDataString(prompt)}?width=768&height=768&seed={seed}&nologo=true";
        HttpResponseMessage resp;
        try
        {
            resp = await _http.GetAsync(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new ImageGenerationException("שירות התמונות לא זמין כרגע", null, ex);
        }

        using (resp)
        {
            if (resp.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests)
            {
                var wait = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(60);
                throw new ImageGenerationException("שירות התמונות עמוס, מנסים שוב", wait);
            }
            if (!resp.IsSuccessStatusCode)
                throw new ImageGenerationException($"שירות התמונות החזיר שגיאה ({(int)resp.StatusCode})");

            var type = resp.Content.Headers.ContentType?.MediaType ?? "";
            if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                throw new ImageGenerationException("שירות התמונות החזיר תגובה לא צפויה");

            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            var ext = type.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png"
                    : type.Contains("webp", StringComparison.OrdinalIgnoreCase) ? ".webp" : ".jpg";
            return (bytes, ext);
        }
    }
}
