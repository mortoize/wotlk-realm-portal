using System.Net;
using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

public interface IMigrationSourceReader { Task<MigrationSource> Read(string realm, string name, CancellationToken token); }
public sealed class WarmaneSourceClient(HttpClient http, TimeProvider time) : IMigrationSourceReader
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string, MigrationSource> cache = [];
    private DateTimeOffset nextRequest;
    public async Task<MigrationSource> Read(string realm, string name, CancellationToken token)
    {
        if (!LifecycleRules.SourceRealms.Contains(realm)) throw new DemoException("Ez a forrásrealm nem engedélyezett."); LifecycleRules.Name(name);
        if (!await gate.WaitAsync(TimeSpan.FromSeconds(1), token)) throw new DemoException("A forrás átmenetileg nem elérhető. Próbáld újra később.", 429);
        try {
            var now = time.GetUtcNow(); var key = realm + ":" + name.ToLowerInvariant();
            if (cache.TryGetValue(key, out var old) && old.ObservedAt.AddMinutes(2) > now) return old;
            if (nextRequest > now) throw new DemoException("A forrás átmenetileg nem elérhető. Próbáld újra később.", 429);
            nextRequest = now.AddSeconds(3);
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://armory.warmane.com/api/character/" + Uri.EscapeDataString(name) + "/" + realm + "/summary");
            request.Headers.UserAgent.ParseAdd("RealmPortal-migration/1.0"); request.Headers.Accept.ParseAdd("application/json");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden) {
                nextRequest = now.AddMinutes(5); if (response.Headers.RetryAfter?.Date is {} date && date > nextRequest) nextRequest = date;
                if (response.Headers.RetryAfter?.Delta is {} delta && now + delta > nextRequest) nextRequest = now + delta;
                throw new DemoException("A forrás átmenetileg nem elérhető. Próbáld újra később.", 429);
            }
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 262144) throw new DemoException("A forráskarakter adatai nem tölthetők be.", 422);
            await using var stream = await response.Content.ReadAsStreamAsync(token); using var bytes = new MemoryStream(); var buffer = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(buffer, token)) > 0) { if (bytes.Length + read > 262144) throw new DemoException("A forráskarakter adatai nem tölthetők be.", 422); bytes.Write(buffer, 0, read); }
            MigrationSource result;
            try { result = Parse(bytes.ToArray(), realm, name, now); }
            catch (DemoException) { nextRequest = now.AddMinutes(1); throw; }
            foreach (var expired in cache.Where(x => x.Value.ObservedAt.AddMinutes(2) <= now).Select(x => x.Key).ToArray()) cache.Remove(expired);
            if (cache.Count < 100) cache[key] = result; return result;
        } catch (HttpRequestException) { throw new DemoException("A forráskarakter adatai nem tölthetők be.", 422); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new DemoException("A forráskarakter adatai nem tölthetők be.", 422); }
        finally { gate.Release(); }
    }
    public static MigrationSource Parse(byte[] bytes, string realm, string name, DateTimeOffset observed)
    {
        try {
            using var doc = JsonDocument.Parse(bytes, new() { MaxDepth = 16 }); var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.TryGetProperty("error", out _)) throw new JsonException();
            static string Text(JsonElement r, string key) { var value = r.GetProperty(key).GetString() ?? throw new JsonException(); if (value.Length > 120 || value.Any(char.IsControl)) throw new JsonException(); return value; }
            static int Number(JsonElement r, string key, int max) { var value = r.GetProperty(key); if (!int.TryParse(value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText(), out var number) || number < 0 || number > max) throw new JsonException(); return number; }
            var actual = Text(root, "name"); LifecycleRules.Name(actual);
            if (!actual.Equals(name, StringComparison.OrdinalIgnoreCase) || Text(root, "realm") != realm) throw new JsonException();
            var level = Number(root, "level", 80); if (level < 1) throw new JsonException();
            var equipment = root.GetProperty("equipment"); var professions = root.GetProperty("professions");
            if (equipment.ValueKind != JsonValueKind.Array || equipment.GetArrayLength() > 19 || professions.ValueKind != JsonValueKind.Array || professions.GetArrayLength() > 8) throw new JsonException();
            var items = equipment.EnumerateArray().Select(e => new SourceEquipment(Number(e, "item", int.MaxValue), Text(e, "name"))).ToArray(); if (items.Any(x => x.ItemId < 1)) throw new JsonException();
            var race = Text(root, "race"); var @class = Text(root, "class"); var gender = Text(root, "gender");
            if (!new[] { "Human", "Orc", "Dwarf", "Night Elf", "Undead", "Tauren", "Gnome", "Troll", "Blood Elf", "Draenei" }.Contains(race) || !new[] { "Warrior", "Paladin", "Hunter", "Rogue", "Priest", "Death Knight", "Shaman", "Mage", "Warlock", "Druid" }.Contains(@class) || gender is not ("Male" or "Female")) throw new JsonException();
            return new(actual, realm, level, race, @class, gender, items, professions.EnumerateArray().Select(p => new SourceProfession(Text(p, "name"), Number(p, "skill", 450))).ToArray(), observed);
        } catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or DemoException) { throw new DemoException("A forráskarakter válasza nem értelmezhető.", 422); }
    }
}
