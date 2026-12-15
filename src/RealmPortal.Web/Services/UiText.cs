using System.Globalization;
using System.Text.Json;
namespace RealmPortal.Web.Services;

public sealed record UiLanguage(string Code, string Culture, string Name, Dictionary<string, string> Text);
public sealed class TranslationCatalog
{
    public IReadOnlyDictionary<string, UiLanguage> Languages { get; }
    public IReadOnlySet<string> GameTerms { get; }
    public TranslationCatalog(IWebHostEnvironment environment)
    {
        var files = Directory.GetFiles(Path.Combine(environment.ContentRootPath, "Localization"), "*.json");
        var languages = files.Select(f => JsonSerializer.Deserialize<UiLanguage>(File.ReadAllText(f), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!).ToDictionary(l => l.Code, StringComparer.Ordinal);
        foreach (var language in languages.Values) _ = CultureInfo.GetCultureInfo(language.Culture);
        Languages = languages;
        GameTerms = File.ReadAllLines(Path.Combine(environment.ContentRootPath,"Localization","game-terms.txt")).Where(s=>s.Length>0).ToHashSet(StringComparer.Ordinal);
    }
}
public sealed class UiText(TranslationCatalog catalog)
{
    public string Language => catalog.Languages.Values.FirstOrDefault(l => string.Equals(l.Culture, CultureInfo.CurrentUICulture.Name, StringComparison.OrdinalIgnoreCase))?.Code ?? "hu";
    public IEnumerable<UiLanguage> Languages => catalog.Languages.Values.OrderBy(l => l.Code == "hu" ? 0 : l.Code == "en" ? 1 : 2).ThenBy(l => l.Code, StringComparer.Ordinal);
    public string LanguageName(UiLanguage language) => catalog.Languages[Language].Text.GetValueOrDefault("Language." + language.Code, language.Name);
    public string this[string key] => Text(key);
    public string Text(string? key)
    {
        if (string.IsNullOrEmpty(key)) return "";
        if(Language=="hu"&&catalog.GameTerms.Contains(key))return key;
        if (catalog.Languages[Language].Text.TryGetValue(key, out var text)) return text;
        return catalog.Languages["en"].Text.GetValueOrDefault(key, key);
    }
    public string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentUICulture, Text(key), args);
}
