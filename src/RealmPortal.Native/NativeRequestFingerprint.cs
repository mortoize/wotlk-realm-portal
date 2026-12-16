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
        if(node[nameof(CommandRequest.ProviderCredentials)] is JsonArray credentials)foreach(var c in credentials.OfType<JsonObject>()){if(c[nameof(ProviderCredentialUpdate.WebhookSecret)]?.GetValue<string>()=="")c.Remove(nameof(ProviderCredentialUpdate.WebhookSecret));if(c[nameof(ProviderCredentialUpdate.ClearWebhook)]?.GetValue<bool>()==false)c.Remove(nameof(ProviderCredentialUpdate.ClearWebhook));}
        if (node[nameof(request.Settings)] is JsonObject settings)
        {
            if(request.Settings!.Welcome is null)settings.Remove(nameof(AdminSettings.Welcome));
            if(request.Settings!.Professions is null)settings.Remove(nameof(AdminSettings.Professions));
            if(request.Settings!.Payments is null)settings.Remove(nameof(AdminSettings.Payments));
            if (request.Settings!.Policies is null) settings.Remove(nameof(AdminSettings.Policies));
            if(settings[nameof(AdminSettings.Policies)] is JsonObject policy && !request.Settings!.Policies!.ShowArmoryBots) policy.Remove(nameof(PortalPolicies.ShowArmoryBots));
            if (settings[nameof(AdminSettings.Providers)] is JsonArray providers)
                foreach (var provider in providers.OfType<JsonObject>())
                {
                    if(provider[nameof(ProviderInfo.WebhookId)]?.GetValue<string>()=="")provider.Remove(nameof(ProviderInfo.WebhookId));
                    if(provider[nameof(ProviderInfo.HasWebhookSecret)]?.GetValue<bool>()==false)provider.Remove(nameof(ProviderInfo.HasWebhookSecret));
                    if (provider[nameof(ProviderInfo.Environment)]?.GetValue<string>() == "sandbox") provider.Remove(nameof(ProviderInfo.Environment));
                    if (provider[nameof(ProviderInfo.ClientId)]?.GetValue<string>() == "") provider.Remove(nameof(ProviderInfo.ClientId));
                    if (provider[nameof(ProviderInfo.HasCredentials)]?.GetValue<bool>() == false) provider.Remove(nameof(ProviderInfo.HasCredentials));
                }
        }
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(node)));
    }
}
