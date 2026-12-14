using System.Text.Json.Serialization;
namespace RealmPortal.Contracts;

/// <summary>Trusted Web caller identity; it represents the same WotLK account.</summary>
public sealed record PortalActor(string AuthDomainId, string AccountId, string Name, bool IsAdmin);
/// <summary>A synthetic realm; never a live server connection.</summary>
public sealed record RealmInfo(string Id, string Name, bool Online = true);
/// <summary>A profession's demo learning state.</summary>
public sealed record ProfessionInfo(string Key, string Name, int Rank, int KnownRecipes, bool Secondary = false);
/// <summary>Private character projection scoped to its owner or an administrator.</summary>
public sealed record CharacterInfo(string Id, string AccountId, string RealmId, string Name, string ClassKey, int Level, string Spec, bool Online, string? Homebind, string Capital, string Position, string Gold, ProfessionInfo[] Professions, int Revision = 1);
/// <summary>Public armory data without account, inventory or wallet information.</summary>
public sealed record ArmoryHero(string Name, string RealmId, string ClassKey, int Level, string Spec, string[] Equipment);
/// <summary>A synthetic Store product, not a real ItemID.</summary>
public sealed record ProductInfo(string Id, string Name, string Category, string Slot, int Quality, int? ItemLevel, int RequiredLevel, string Source, string Price, string[] Classes, bool Eligible = true);
/// <summary>A synthetic, already eligible marketplace listing.</summary>
public sealed record TradeOffer(string Id, string RealmId, string Kind, string Name, string Seller, string SellerAccountId, string Quantity, string Price, string Detail, string[] Manifest, int Quality = 4, bool Tradable = true);
/// <summary>Integer monetary amounts travel as decimal strings without floating point.</summary>
public sealed record WalletInfo(string Total, string Held, string Available);
/// <summary>Human world entry and claim are separate states.</summary>
public sealed record RewardInfo(string Activity, bool Eligible, bool Claimed, bool Automatic, DateTimeOffset ExpiresAt);
/// <summary>Immutable demo ledger entry.</summary>
public sealed record LedgerLine(string Label, string Amount, string Reference, DateTimeOffset At);
/// <summary>FastForward's supported request profile.</summary>
public sealed record FastForwardOptions(string Mode, string ClassKey, int Level, string Gear, string Spec);
/// <summary>Profession/recipe product selection.</summary>
public sealed record ProfessionOptions(string Key, int Rank);
/// <summary>Typed UI quote request; it never contains SOAP or SQL text.</summary>
public sealed record QuoteRequest(string Kind, string RealmId, string? CharacterId, string? ProductId = null, FastForwardOptions? FastForward = null, ProfessionOptions? Profession = null);
/// <summary>A frozen, expiring, account-scoped quote.</summary>
public sealed record QuoteInfo(string Id, string Kind, string Name, string RealmId, string? CharacterId, string Target, int Revision, string Price, DateTimeOffset ExpiresAt, string[] Details, QuoteRequest Request);
/// <summary>Dummy fulfillment states are distinct from native receipts.</summary>
public sealed record OrderInfo(string Id, string Name, string Target, string RealmId, string Price, string Status, string QuoteId, DateTimeOffset CreatedAt, string Note);
/// <summary>Provider availability is explicit; only Dummy executes.</summary>
public sealed record ProviderInfo(string Id, string Name, bool Enabled, string Status);
/// <summary>Admin-only realm configuration; no credential values are returned.</summary>
public sealed record RealmSettings(string Id, string Name, string SoapHost, int SoapPort, bool Enabled);
/// <summary>In-memory administrator settings; no real backend configuration is changed.</summary>
public sealed record AdminSettings(RealmSettings[] Realms, Dictionary<string, string> Prices, Dictionary<string, bool> Services, ProviderInfo[] Providers, bool AutomaticRewards, string ClaimExpiry, string TradeFee, int ListingHours, string Theme, string ThemeManifest);
/// <summary>Administrator audit projection.</summary>
public sealed record AuditLine(string Actor, string Action, string Reason, string Result, DateTimeOffset At);
/// <summary>Admin payload is omitted entirely from normal player snapshots.</summary>
public sealed record AdminSnapshot(AdminSettings Settings, CharacterInfo[] Characters, OrderInfo[] Orders, AuditLine[] Audit);
/// <summary>One UI bootstrap response from the dummy Functions adapter.</summary>
public sealed record PortalSnapshot(PortalActor Account, RealmInfo[] Realms, CharacterInfo[] Characters, ProductInfo[] Products, TradeOffer[] Offers, WalletInfo Wallet, RewardInfo Reward, OrderInfo[] Orders, LedgerLine[] Ledger, string CatalogVersion, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AdminSnapshot? Admin = null, string DefaultTheme = "dalaran");
/// <summary>Bounded demo commands; this is not a native administration console.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DemoOperation>))]
public enum DemoOperation { TopUp, SetActivity, ClaimReward, ConfirmQuote, ResolveOrder, Unstuck, SaveSettings, CharacterAction, PreviewTransfer, ValidateTheme, ActivateTheme, ResetDemo }
/// <summary>Demo operation payload with account authority supplied by the Web server.</summary>
public sealed record CommandRequest(string RequestId, DemoOperation Operation, string? RealmId = null, string? CharacterId = null, string? Value = null, string? QuoteId = null, string? Amount = null, string? Reason = null, int? Level = null, FastForwardOptions? FastForward = null, AdminSettings? Settings = null, int? ExpectedRevision = null);
/// <summary>Updated synthetic UI state after a command.</summary>
public sealed record CommandResult(string Message, PortalSnapshot Snapshot);
/// <summary>The replaceable backend boundary used by the Web application.</summary>
public interface IPortalBackend
{
    Task<PortalSnapshot> GetSnapshotAsync(PortalActor actor, CancellationToken token = default);
    Task<QuoteInfo> CreateQuoteAsync(PortalActor actor, QuoteRequest request, CancellationToken token = default);
    Task<CommandResult> ExecuteAsync(PortalActor actor, CommandRequest request, CancellationToken token = default);
    Task<CharacterInfo[]> SearchCharactersAsync(PortalActor actor, string query, string realm, CancellationToken token = default);
    Task<ArmoryHero[]> GetArmoryAsync(CancellationToken token = default);
}
