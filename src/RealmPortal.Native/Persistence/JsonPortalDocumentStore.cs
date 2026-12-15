using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

/// <summary>Explicit compatibility provider; native production uses MySQL.</summary>
public sealed class JsonPortalDocumentStore : IPortalDocumentStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly string? path;
    private NativePortalDocument document;
    public JsonPortalDocumentStore(NativeOptions options)
    {
        path = string.IsNullOrEmpty(options.StatePath) ? null : Path.GetFullPath(options.StatePath);
        document = path is not null && File.Exists(path) ? JsonSerializer.Deserialize<NativePortalDocument>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("Invalid portal state.") : NativePortalState.Defaults(options);
        if (document.SchemaVersion != 1) throw new InvalidDataException("Unsupported portal state schema.");
    }
    public Task InitializeAsync(CancellationToken token = default) => Task.CompletedTask;
    private static NativePortalDocument Copy(NativePortalDocument value) => JsonSerializer.Deserialize<NativePortalDocument>(JsonSerializer.SerializeToUtf8Bytes(value, Json), Json)!;
    public async Task<NativePortalDocument> ReadAsync(bool configurationOnly = false, CancellationToken token = default)
    { await gate.WaitAsync(token); try { var result = Copy(document); if (configurationOnly) { result.Receipts.Clear(); result.Audit.Clear(); } return result; } finally { gate.Release(); } }
    public async Task UpdateAsync(Action<NativePortalDocument> change, CancellationToken token = default)
    {
        if (path is null) throw new DemoException("Az adminisztráció nincs engedélyezve.", 503);
        await gate.WaitAsync(token);
        try
        {
            var next = Copy(document); change(next);
            if (next.Receipts.Count > 5000) throw new DemoException("A műveleti tárhely megtelt. Kérd az üzemeltető segítségét.", 503);
            next.Audit = next.Audit.TakeLast(2000).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".pending";
            await File.WriteAllBytesAsync(temporary, JsonSerializer.SerializeToUtf8Bytes(next, Json), token);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporary, path, true); document = next;
        }
        finally { gate.Release(); }
    }
}
