using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Jose;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

/// <summary>Bounded JOSE-library integration. No password, plaintext fallback or decompression is retained.</summary>
public static class MigrationPackageReader
{
    public const int MaximumEnvelopeChars = 3_000_000;
    public const string MediaType = "realmportal-transfer-review+jwe";
    public const int Iterations = 210_000;
    public static readonly JwtSettings JoseSettings = new JwtSettings().RegisterJwa(JweAlgorithm.PBES2_HS512_A256KW,
        new Pbse2HmacShaKeyManagementWithAesKeyWrap(256, new AesKeyWrapManagement(256), Iterations, Iterations));
    public static readonly string[] SectionKeys = ["equipment", "inventory", "bank", "keyring", "completed-quests", "active-quests", "achievements", "combat-pets", "companions", "mounts", "skills", "spells", "professions", "talents"];
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };
    public static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static string Canonical<T>(T value)
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(value, Json));
        using var stream = new MemoryStream(); using (var writer = new Utf8JsonWriter(stream)) Write(writer, doc.RootElement);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
    private static void Write(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object) { writer.WriteStartObject(); foreach (var p in value.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal)) { writer.WritePropertyName(p.Name); Write(writer, p.Value); } writer.WriteEndObject(); }
        else if (value.ValueKind == JsonValueKind.Array) { writer.WriteStartArray(); foreach (var v in value.EnumerateArray()) Write(writer, v); writer.WriteEndArray(); }
        else value.WriteTo(writer);
    }
    public static MigrationPayload Open(string envelope, string password)
    {
        if (envelope is null || envelope.Length is < 100 or > MaximumEnvelopeChars || password is null || password.Length is < 8 or > 128) throw Invalid();
        byte[]? plain = null;
        try {
            var parts = envelope.Split('.');
            if (parts.Length != 5 || parts[0].Length > 1024 || parts.Any(x => !Regex.IsMatch(x, "\\A[A-Za-z0-9_-]+\\z", RegexOptions.CultureInvariant))) throw Invalid();
            using var header = JsonDocument.Parse(Base64Url.Decode(parts[0]), new() { MaxDepth = 4 }); var root = header.RootElement;
            var names = root.EnumerateObject().Select(x => x.Name).ToArray();
            if (names.Distinct().Count() != names.Length || names.Except(new[] { "alg", "enc", "p2c", "p2s", "typ" }).Any() || names.Length != 5
                || root.GetProperty("typ").GetString() != MediaType || root.GetProperty("alg").GetString() != "PBES2-HS512+A256KW"
                || root.GetProperty("enc").GetString() != "A256GCM" || root.GetProperty("p2c").GetInt32() != Iterations
                || Base64Url.Decode(root.GetProperty("p2s").GetString()!).Length is < 8 or > 64
                || Base64Url.Decode(parts[1]).Length != 40 || Base64Url.Decode(parts[2]).Length != 12 || Base64Url.Decode(parts[4]).Length != 16) throw Invalid();
            plain = JWT.DecodeBytes(envelope, password, JweAlgorithm.PBES2_HS512_A256KW, JweEncryption.A256GCM, settings: JoseSettings);
            if (plain.Length > 2_000_000) throw Invalid();
            using var document = JsonDocument.Parse(plain, new() { MaxDepth = 16 }); ValidateJson(document.RootElement);
            return JsonSerializer.Deserialize<MigrationPayload>(plain, Json) ?? throw Invalid();
        }
        catch (Exception e) when (e is not OperationCanceledException && e is not OutOfMemoryException) { throw Invalid(); }
        finally { if (plain is not null) CryptographicOperations.ZeroMemory(plain); }
    }
    private static void ValidateJson(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object) {
            var names = new HashSet<string>(StringComparer.Ordinal); foreach (var p in value.EnumerateObject()) { if (!names.Add(p.Name) || names.Count > 64 || p.Name.Length > 64 || p.Name.Any(char.IsControl)) throw Invalid(); ValidateJson(p.Value); }
        } else if (value.ValueKind == JsonValueKind.Array) { if (value.GetArrayLength() > 20_000) throw Invalid(); foreach (var item in value.EnumerateArray()) ValidateJson(item); }
        else if (value.ValueKind == JsonValueKind.String && (value.GetString()!.Length > 512 || value.GetString()!.Any(char.IsControl))) throw Invalid();
        else if (value.ValueKind == JsonValueKind.Number && value.GetRawText().Length > 64) throw Invalid();
    }
    public static void Validate(MigrationPayload payload, MigrationRequestRow request, MigrationCapture capture, DateTimeOffset now)
    {
        if (payload.Version != 1 || payload.RequestId != request.Id || payload.CaptureCode != capture.Code || payload.Source is null || payload.Sections is null
            || capture.ExpiresAt < now || payload.CollectedAt < capture.ExpiresAt.AddHours(-24).AddMinutes(-5) || payload.CollectedAt > now.AddMinutes(5)
            || payload.Source.Realm != request.SourceRealm || !string.Equals(payload.Source.Name, request.SourceName, StringComparison.OrdinalIgnoreCase)
            || payload.Source.Level is < 1 or > 80 || payload.Source.Guid is null || !Regex.IsMatch(payload.Source.Guid, "\\A0x[0-9A-F]{16}\\z", RegexOptions.CultureInvariant)
            || payload.Source.Guid == "0x0000000000000000" || payload.Sections.Length != SectionKeys.Length
            || !payload.Sections.Select(x => x.Key).Order().SequenceEqual(SectionKeys.Order())) throw Structure();
        var source = JsonSerializer.Deserialize<MigrationSource>(request.Snapshot)!;
        if (payload.Source.Race != source.Race || payload.Source.Class != source.Class || payload.Source.Gender != source.Gender) throw Structure();
        foreach (var section in payload.Sections) {
            if (section.Entries is null || section.Entries.Length > Limit(section.Key) || section.ObservedAt > payload.CollectedAt.AddMinutes(5) || section.ObservedAt < capture.ExpiresAt.AddHours(-24).AddMinutes(-5)
                || section.State is not ("complete" or "not-applicable") || section.State == "not-applicable" && (section.Key != "combat-pets" || payload.Source.Class is "Hunter" or "Warlock" || section.Entries.Length != 0)) throw Structure();
            foreach (var entry in section.Entries) {
                if (section.Key is "completed-quests" or "spells" or "mounts" or "companions") { if (!entry.TryGetInt32(out var id) || id is < 1 or > 10_000_000) throw Structure(); }
                else {
                    if (entry.ValueKind != JsonValueKind.Object) throw Structure();
                    if (section.Key is "equipment" or "inventory" or "bank" or "keyring") {
                        if (!entry.TryGetProperty("itemId", out var item) || !item.TryGetInt32(out var itemId) || itemId is < 1 or > 10_000_000
                            || !entry.TryGetProperty("count", out var count) || !count.TryGetInt32(out var n) || n is < 1 or > 1000
                            || !entry.TryGetProperty("instance", out var instance) || instance.ValueKind != JsonValueKind.String || instance.GetString()!.Length is < 1 or > 64
                            || !entry.TryGetProperty("slot", out var slot) || !slot.TryGetInt32(out var s) || s is < 0 or > 255) throw Structure();
                    } else if (section.Key == "professions") {
                        if (!entry.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String || name.GetString()!.Length is < 1 or > 80
                            || !entry.TryGetProperty("skill", out var skill) || !skill.TryGetInt32(out var n) || n is < 1 or > 450) throw Structure();
                    } else if (!entry.TryGetProperty("id", out var id) || !id.TryGetInt32(out var n) || n is < 1 or > 10_000_000) throw Structure();
                }
            }
            if (section.Key is "completed-quests" or "spells" or "mounts" or "companions" && section.Entries.Select(x => x.GetInt32()).Distinct().Count() != section.Entries.Length) throw Structure();
        }
        var items = payload.Sections.Where(x => x.Key is "equipment" or "inventory" or "bank" or "keyring").SelectMany(x => x.Entries).ToArray();
        if (items.Select(x => x.GetProperty("instance").GetString()).Distinct(StringComparer.Ordinal).Count() != items.Length) throw Structure();
    }
    public static int Limit(string key) => key switch { "equipment" => 19, "inventory" or "bank" or "keyring" => 500, "professions" => 8, "talents" => 500, "combat-pets" => 10, "active-quests" => 25, _ => 20_000 };
    public static MigrationComparison[] Compare(MigrationPayload payload, MigrationSource source) => [
        new("level", payload.Source.Level == source.Level ? "match" : "conflict", payload.Source.Level.ToString(), source.Level.ToString()),
        new("equipment", payload.Sections.Single(x => x.Key == "equipment").Entries.Select(x => x.GetProperty("itemId").GetInt32()).Order().SequenceEqual(source.Equipment.Select(x => x.ItemId).Order()) ? "match" : "conflict", string.Join(", ", payload.Sections.Single(x => x.Key == "equipment").Entries.Select(x => x.GetProperty("itemId").GetInt32())), string.Join(", ", source.Equipment.Select(x => x.ItemId))),
        new("professions", Professions(payload).SequenceEqual(source.Professions.Select(x => x.Name + ":" + x.Skill).Order()) ? "match" : "conflict", string.Join(", ", Professions(payload)), string.Join(", ", source.Professions.Select(x => x.Name + ":" + x.Skill)))
    ];
    private static string[] Professions(MigrationPayload payload) => payload.Sections.Single(x => x.Key == "professions").Entries.Select(x => x.GetProperty("name").GetString() + ":" + x.GetProperty("skill").GetInt32()).Order().ToArray();
    private static DemoException Invalid() => new("A csomag nem nyitható meg. Ellenőrizd a jelszót és a fájl formátumát.");
    private static DemoException Structure() => new("A csomag hiányos, lejárt vagy nem ehhez a kérelemhez tartozik.");
}
