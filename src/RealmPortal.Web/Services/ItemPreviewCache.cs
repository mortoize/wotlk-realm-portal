using RealmPortal.Contracts;

namespace RealmPortal.Web.Services;

// Public item data, scoped to one circuit. No per-row prefetch or account data.
public sealed class ItemPreviewCache(IPortalBackend backend)
{
    private readonly Dictionary<string, Task<ItemInfo?>> entries = [];
    public async Task<ItemInfo?> GetAsync(string id, CancellationToken token)
    {
        if (!entries.TryGetValue(id, out var pending))
        {
            if (entries.Count >= 128) entries.Clear();
            entries[id] = pending = backend.GetItemAsync(id);
        }
        try
        {
            var item = await pending.WaitAsync(token);
            if (item is null) entries.Remove(id);
            return item;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch { entries.Remove(id); throw; }
    }
}
