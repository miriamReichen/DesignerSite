using System.Text.Encodings.Web;
using System.Text.Json;

namespace DesignerSite.Storage;

/// <summary>
/// Stores one JSON document in a file. All access is serialized with a lock,
/// and writes go through a temp file so a crash cannot leave a half-written file.
/// </summary>
public sealed class JsonFileStore<T> where T : class
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _path;
    private readonly Func<T> _factory;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonFileStore(string path, Func<T> factory)
    {
        _path = path;
        _factory = factory;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    }

    public async Task<T> ReadAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try { return await LoadAsync(ct); }
        finally { _lock.Release(); }
    }

    /// <summary>Reads the document, applies <paramref name="mutate"/>, saves it, and returns the mutation result.</summary>
    public async Task<TResult> UpdateAsync<TResult>(Func<T, TResult> mutate, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var data = await LoadAsync(ct);
            var result = mutate(data);
            await SaveAsync(data, ct);
            return result;
        }
        finally { _lock.Release(); }
    }

    public Task UpdateAsync(Action<T> mutate, CancellationToken ct = default) =>
        UpdateAsync<bool>(d => { mutate(d); return true; }, ct);

    public async Task WriteAsync(T data, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try { await SaveAsync(data, ct); }
        finally { _lock.Release(); }
    }

    public bool Exists => File.Exists(_path);

    private async Task<T> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(_path)) return _factory();
        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<T>(stream, Options, ct) ?? _factory();
    }

    private async Task SaveAsync(T data, CancellationToken ct)
    {
        var tmp = _path + ".tmp";
        await using (var stream = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(stream, data, Options, ct);
        }
        File.Move(tmp, _path, overwrite: true);
    }
}
