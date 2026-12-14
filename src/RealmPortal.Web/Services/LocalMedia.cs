namespace RealmPortal.Web.Services;

public sealed class LocalMedia
{
    private readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);
    public bool Ready => files.Keys.Any(k => k.EndsWith(".dbc", StringComparison.OrdinalIgnoreCase));
    public LocalMedia(IConfiguration config, IWebHostEnvironment environment)
    {
        var root = Path.GetFullPath(config["Media:Root"] ?? Path.Combine(environment.ContentRootPath, "../../media/client"));
        if (!Directory.Exists(root)) return;
        foreach (var file in Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            if (!new[] { ".dbc", ".m2", ".skin", ".anim", ".blp" }.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/'); files.TryAdd(relative, file);
            if (relative.StartsWith("enUS/", StringComparison.OrdinalIgnoreCase)) files.TryAdd(relative[5..], file);
        }
    }
    public string? Find(string? path) => path is not null && files.TryGetValue(path.Replace('\\', '/'), out var value) ? value : null;
}
