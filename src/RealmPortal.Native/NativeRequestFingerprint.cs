using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

/// <summary>Retains the original command fingerprint when newly added optional fields are unused.</summary>
public static class NativeRequestFingerprint
{
    public static string Hash(CommandRequest request)
    {
        var node = JsonSerializer.SerializeToNode(request)!.AsObject();
        if (request.ProviderCredentials is not { Length: > 0 }) node.Remove(nameof(request.ProviderCredentials));
        if (node[nameof(request.Settings)] is JsonObject settings)
        {
            if (request.Settings!.Policies is null) settings.Remove(nameof(AdminSettings.Policies));
            if (settings[nameof(AdminSettings.Providers)] is JsonArray providers)
                foreach (var provider in providers.OfType<JsonObject>())
                {
                    if (provider[nameof(ProviderInfo.Environment)]?.GetValue<string>() == "sandbox") provider.Remove(nameof(ProviderInfo.Environment));
                    if (provider[nameof(ProviderInfo.ClientId)]?.GetValue<string>() == "") provider.Remove(nameof(ProviderInfo.ClientId));
                    if (provider[nameof(ProviderInfo.HasCredentials)]?.GetValue<bool>() == false) provider.Remove(nameof(ProviderInfo.HasCredentials));
                }
        }
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(node)));
    }
}
