using System.Globalization;
using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Trade;

/// <summary>API/schema1 of mod-portal-trade. Scope includes physical storage and the original SOAP principal.</summary>
public sealed record NativeTradeScope(string Realm, string AuthDomain, string Environment, string StorageId, string Principal);
public sealed record NativeTradeCapabilities(NativeTradeScope Scope, bool Ready, bool NewReserves, bool Items, bool Gold, bool Characters, string MoneyCap, string Error);
public sealed record NativeTradeResponse(string RequestId, string OperationId, string Action, string Status, string Effect, bool Durable, string Error, JsonElement? Receipt, JsonElement? Escrow)
{
    public bool Completed => Durable && Status == "completed" && Receipt is not null && (Action,Effect) is ("reserve","reserved") or ("commit","committed") or ("return","returned");
    public bool DefinitiveNoEffect => Durable && Status is "rejected" or "cancelled" && Effect == "none";
}

/// <summary>Only a typed command builder/parser. It never grants assets or treats transport success as completion.</summary>
public static class NativeTradeProtocol
{
    public static string Identifier(string value, int limit = 64)
    {
        if (value is null || value.Length < 1 || value.Length > limit || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_'))) throw new InvalidDataException("Invalid native Trade identifier.");
        return value;
    }
    public static string Number(string value, ulong maximum = uint.MaxValue, bool zero = false)
    {
        if (value is null || value.Length is < 1 or > 20 || value.Length > 1 && value[0] == '0' || value.Any(c => c is < '0' or > '9') || !ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n > maximum || !zero && n == 0) throw new InvalidDataException("Invalid native Trade number.");
        return value;
    }
    private static string Prefix(string verb, NativeTradeScope scope, bool discover = false)
    {
        Identifier(scope.Principal, 100);
        var text = $"portaltrade {verb} --realm {Number(scope.Realm)} --auth-domain {Identifier(scope.AuthDomain)} --environment {Identifier(scope.Environment)}";
        return discover && scope.StorageId.Length == 0 ? text : text + " --storage-id " + Identifier(scope.StorageId);
    }
    private static string Kind(string value) => TradeRules.Kind(value) ? value : throw new InvalidDataException("Invalid native Trade kind.");
    public static string Capabilities(NativeTradeScope scope) => Prefix("capabilities", scope, true);
    public static string Preview(NativeTradeScope scope, string kind, string account, string character, int page = 1, string? item = null)
    {
        if (page is < 1 or > 10000 || kind != "item" && (page != 1 || item is not null)) throw new InvalidDataException("Invalid native Trade page.");
        var text = Prefix("preview", scope) + $" --kind {Kind(kind)} --source-account {Number(account)} --source-character {Number(character)}";
        if (kind == "item") text += item is null ? " --page " + page.ToString(CultureInfo.InvariantCulture) : " --item " + Number(item);
        return text;
    }
    public static string Reserve(NativeTradeScope scope, string request, string kind, string account, string character, string birth, string revision, string? item = null, string? quantity = null)
    {
        var text = Prefix("reserve", scope) + $" --request-id {Identifier(request, 100)} --kind {Kind(kind)} --source-account {Number(account)} --source-character {Number(character)} --source-birth {Number(birth, ulong.MaxValue)} --revision {Identifier(revision, 128)}";
        if (kind == "item") text += " --item " + Number(item!) + " --quantity " + Number(quantity!);
        else if (kind == "gold" && item is null) text += " --quantity " + Number(quantity!);
        else if (item is not null || quantity is not null) throw new InvalidDataException("Unrelated native Trade asset fields.");
        return text;
    }
    public static string Commit(NativeTradeScope scope, string request, string escrow, string revision, string kind, string account, string? character = null, string? birth = null)
    {
        Kind(kind);
        var text = Prefix("commit", scope) + $" --request-id {Identifier(request, 100)} --escrow-id {Identifier(escrow)} --revision {Identifier(revision, 128)} --receiver-account {Number(account)}";
        if (kind != "character") text += " --receiver-character " + Number(character!) + " --receiver-birth " + Number(birth!, ulong.MaxValue);
        else if (character is not null || birth is not null) throw new InvalidDataException("Unrelated whole-character receiver fields.");
        return text;
    }
    public static string Return(NativeTradeScope scope, string request, string escrow, string revision) => Prefix("return", scope) + $" --request-id {Identifier(request, 100)} --escrow-id {Identifier(escrow)} --revision {Identifier(revision, 128)}";
    public static string Status(NativeTradeScope scope, string request) => Prefix("status", scope) + " --request-id " + Identifier(request, 100);
    public static string Cancel(NativeTradeScope scope, string request, string originalRequest) => Prefix("cancel", scope) + $" --request-id {Identifier(request, 100)} --target-request-id {Identifier(originalRequest, 100)}";

    public static JsonDocument Read(string text, NativeTradeScope expected, bool discovery = false)
    {
        if (text is null || text.Length > 100_000) throw new InvalidDataException("Native Trade response exceeds its bound.");
        var start = text.IndexOf('{'); var end = text.LastIndexOf('}');
        if (start < 0 || end < start) throw new InvalidDataException("Native Trade JSON is missing.");
        var json = JsonDocument.Parse(text[start..(end + 1)], new JsonDocumentOptions { MaxDepth = 16 });
        try {
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Any(g => g.Count() > 1) || root.GetProperty("api").GetInt32() != 1 || root.TryGetProperty("schema", out var schema) && schema.GetInt32() != 1 || Text(root, "realm") != expected.Realm || Text(root, "auth_domain") != expected.AuthDomain || Text(root, "environment") != expected.Environment) throw new InvalidDataException("Native Trade scope/API mismatch.");
            var storage = Identifier(Text(root, "storage_id"));
            if ((!discovery || expected.StorageId.Length > 0) && storage != expected.StorageId) throw new InvalidDataException("Native Trade storage changed.");
            return json;
        } catch { json.Dispose(); throw; }
    }
    public static string Text(JsonElement root, string key) => root.GetProperty(key).GetString() ?? throw new InvalidDataException("Native Trade field is null.");
    public static NativeTradeCapabilities ReadCapabilities(string text, NativeTradeScope scope)
    {
        using var json = Read(text, scope, true); var r = json.RootElement;
        if (r.GetProperty("partial_stack").GetBoolean() || r.GetProperty("mail_delivery").GetBoolean()) throw new InvalidDataException("Unsupported native Trade capability contract.");
        return new(scope with { StorageId = Text(r, "storage_id") }, Text(r, "status") == "ready", r.GetProperty("new_reserves").GetBoolean(), r.GetProperty("item").GetBoolean(), r.GetProperty("gold").GetBoolean(), r.GetProperty("character").GetBoolean(), Number(Text(r, "money_cap")), Text(r, "error"));
    }
    public static NativeTradeResponse ReadOperation(string text, NativeTradeScope scope, string request, string action)
    {
        if (action is not ("reserve" or "commit" or "return" or "cancel")) throw new InvalidDataException("Invalid native Trade action.");
        using var json = Read(text, scope); var r = json.RootElement;
        if (Text(r, "request_id") != request) throw new InvalidDataException("Native Trade request mismatch.");
        var durable = r.GetProperty("durable").GetBoolean();
        var observedAction = r.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";
        if (durable && observedAction != action) throw new InvalidDataException("Native Trade action mismatch.");
        var status = Text(r, "status"); var effect = Text(r, "effect");
        if (status is not ("accepted" or "received" or "admitting" or "waiting" or "applying" or "finalizing" or "completed" or "rejected" or "cancelled" or "unknown") || effect is not ("none" or "unknown" or "reserved" or "committed" or "returned")) throw new InvalidDataException("Unknown native Trade state.");
        var operation = durable ? Identifier(Text(r, "operation_id")) : "";
        JsonElement? receipt = r.TryGetProperty("receipt", out var p) && p.ValueKind == JsonValueKind.Object ? p.Clone() : null;
        JsonElement? escrow = r.TryGetProperty("escrow", out var e) && e.ValueKind == JsonValueKind.Object ? e.Clone() : null;
        return new(request, operation, action, status, effect, durable, Text(r, "error"), receipt, escrow);
    }
}
