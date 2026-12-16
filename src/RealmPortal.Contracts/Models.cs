using System.Text.Json.Serialization;
namespace RealmPortal.Contracts;

/// <summary>Trusted Web caller identity; it represents the same WotLK account.</summary>
public sealed record PortalActor(string AuthDomainId, string AccountId, string Name, bool IsAdmin, [property: JsonIgnore] string? SessionToken = null, bool SecurityOnly=false);
/// <summary>Version-one login contract. Password and TOTP are used only by the explicit Native backend.</summary>
public sealed record DemoLoginRequest(string Account, string Code, string Area, string? Password = null, string? ClientAddress = null, string RecoveryCode="");
/// <summary>Identity verified by Functions; the Web owns the resulting session cookie.</summary>
public sealed record DemoLoginResponse(PortalActor Account, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SessionToken = null);
/// <summary>Capabilities and public realm identities for the selected backend mode.</summary>
public sealed record PortalRuntime(string Mode, bool NativeConnections, bool RegistrationEnabled, RealmInfo[] Realms, bool AchievementsAvailable = true, [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? PortalTitle = null, bool AdministrationEnabled = false, string Theme = "dalaran", bool EmailRequired=false, bool SetupRequired=false,WelcomeSettings? Welcome=null);
/// <summary>Creates a native WotLK account; no roles or account identifier can be supplied.</summary>
public sealed record RegistrationRequest(string Account, string Password, string ConfirmPassword, string? Email = null, string? ClientAddress = null, string Language="hu");
/// <summary>Registration acknowledgement without credentials or automatic login.</summary>
public sealed record RegistrationResult(string Account, string Message, bool PendingEmail=false);
/// <summary>Public service status without realm hosts, credentials or account data.</summary>
public sealed record PortalStatus(string Service, string Mode, bool NativeConnections, RealmInfo[] Realms, DateTimeOffset CheckedAt);
/// <summary>Admin realm targets; a probe never saves configuration.</summary>
public sealed record RealmProbeRequest(RealmSettings[] Realms);
/// <summary>Probe result identifies whether a native connection was attempted.</summary>
public sealed record RealmProbeResult(string Message, bool NativeConnections, RealmInfo[] Realms);
/// <summary>Public realm identity and availability for the selected backend mode.</summary>
public sealed record RealmInfo(string Id, string Name, bool Online = true);
/// <summary>A profession's demo learning state.</summary>
public sealed record ProfessionRecipe(int SpellId,string Name,string Icon="");
public sealed record ProfessionInfo(string Key, string Name, int Rank, int KnownRecipes, bool Secondary = false,int MaxRank=450,ProfessionRecipe[]? Recipes=null);
/// <summary>Private character projection scoped to its owner or an administrator.</summary>
public sealed record CharacterInfo(string Id, string AccountId, string RealmId, string Name, string ClassKey, int Level, string Spec, bool Online, string? Homebind, string Capital, string Position, string Gold, ProfessionInfo[] Professions, int Revision = 1, bool IsBot = false, bool IsDead = false, bool ResurrectionPending = false, DateTimeOffset? UnstuckAvailableAt = null, int PendingServiceFlags = 0);
/// <summary>Public armory data without account, inventory or wallet information.</summary>
public sealed record ArmoryQuery(string Search = "", string Realm = "all", string Class = "all", string Faction = "all", string Sort = "name", bool Descending = false, int Page = 1, int PageSize = 10, int MinLevel = 1, int MaxLevel = 80,string Online="all");
public sealed record ArmoryHero(string Id, string Name, string RealmId, string ClassKey, string Race, string Faction, int Level, string Spec, string Guild, int AverageItemLevel, int? AchievementPoints, int HonorableKills, bool Online, bool IsBot = false);
public sealed record ArmoryPage(ArmoryHero[] Rows, int Total, int Page, int PageSize, int Pages);
public sealed record CharacterAppearance(int Race, int Gender, int ClassId, int Skin, int Face, int HairStyle, int HairColor, int FacialStyle);
public sealed record EquipmentSlotInfo(int Slot, string Name, ItemInfo? Item);
public sealed record CharacterStat(string Name, string Value,string Group="Attributes");
public sealed record TalentNode(int Id,int SpellId,string Name,int Row,int Column,int Rank,int MaxRank,string Icon="",int RequiresTalentId=0,int RequiresRank=0);
public sealed record TalentTree(int Id,string Name,int Points,TalentNode[] Nodes);
public sealed record GlyphInfo(int Id,string Name,string Type,string Icon="");
public sealed record TalentBuild(string Name, string Distribution, bool Active,int Group=0,TalentTree[]? Trees=null,GlyphInfo[]? Glyphs=null);
public sealed record CharacterAchievement(int Id,string Name,string Description,int Points,int CategoryId,string Category,DateTimeOffset? CompletedAt,string Icon="");
public sealed record ArmoryCharacter(ArmoryHero Hero, CharacterAppearance Appearance, EquipmentSlotInfo[] Equipment, CharacterStat[] Stats, ProfessionInfo[] Professions, TalentBuild[] Talents, DateTimeOffset UpdatedAt, bool Synthetic = true,CharacterAchievement[]? Achievements=null);
public sealed record ItemStat(string Name, string Value);
public sealed record ItemInfo(string Id, int ItemId, string Name, int Quality, string Slot, int EquipmentSlot, int ItemLevel, int RequiredLevel, string Binding, string Source, string Icon, int AppearanceItemId, ItemStat[] Stats, string[] Sockets, string Enchant, string Description, bool Synthetic = true, bool IsHeroic = false,string Faction="");
/// <summary>A synthetic Store product, not a real ItemID.</summary>
public sealed record ProductInfo(string Id, string Name, string Category, string Slot, int Quality, int? ItemLevel, int RequiredLevel, string Source, string Price, string[] Classes, bool Eligible = true, int AppearanceItemId = 0);
/// <summary>A synthetic, already eligible marketplace listing.</summary>
public sealed record TradeOffer(string Id, string RealmId, string Kind, string Name, string Seller, string SellerAccountId, string Quantity, string Price, string Detail, string[] Manifest, int Quality = 4, bool Tradable = true);
/// <summary>Integer monetary amounts travel as decimal strings without floating point.</summary>
public sealed record WalletInfo(string Total, string Held, string Available);
/// <summary>Human world entry and claim are separate states.</summary>
public sealed record RewardInfo(string Activity, bool Eligible, bool Claimed, bool Automatic, DateTimeOffset ExpiresAt, int Amount=1);
/// <summary>Immutable demo ledger entry.</summary>
public sealed record LedgerLine(string Label, string Amount, string Reference, DateTimeOffset At);
/// <summary>FastForward's supported request profile.</summary>
public sealed record FastForwardOptions(string Mode, string ClassKey, int Level, string Gear, string Spec);
/// <summary>Profession/recipe product selection.</summary>
public sealed record ProfessionOptions(string Key, int Rank=450,string Recipes="all",string? Specialization=null);
/// <summary>Typed UI quote request; it never contains SOAP or SQL text.</summary>
public sealed record AdminActionOptions(string Action,int Level=80,string Reason="",string TargetAccount="");
public sealed record QuoteRequest(string Kind, string RealmId, string? CharacterId, string? ProductId = null, FastForwardOptions? FastForward = null, ProfessionOptions? Profession = null, AdminActionOptions? AdminAction = null);
/// <summary>A frozen, expiring, account-scoped quote.</summary>
public sealed record QuoteInfo(string Id, string Kind, string Name, string RealmId, string? CharacterId, string Target, int Revision, string Price, DateTimeOffset ExpiresAt, string[] Details, QuoteRequest Request,ProfessionQuoteDetails? Profession=null);
/// <summary>Dummy fulfillment states are distinct from native receipts.</summary>
public sealed record OrderInfo(string Id, string Name, string Target, string RealmId, string Price, string Status, string QuoteId, DateTimeOffset CreatedAt, string Note,bool? CanCancel=null);
/// <summary>Provider availability is explicit; only Dummy executes.</summary>
public sealed record ProviderInfo(string Id, string Name, bool Enabled, string Status, string Environment="sandbox", string ClientId="", bool HasCredentials=false, string WebhookId="", bool HasWebhookSecret=false);
/// <summary>Admin-only realm configuration; no credential values are returned.</summary>
public sealed record RealmSettings(string Id, string Name, string SoapHost, int SoapPort, bool Enabled, string Username="",bool HasCredentials=false);
public sealed record RealmCredentialUpdate(string RealmId,string Password);
/// <summary>Admin configuration. Dummy is in memory; Native persists its private portal journal.</summary>
public sealed record AdminSettings(RealmSettings[] Realms, Dictionary<string, string> Prices, Dictionary<string, bool> Services, ProviderInfo[] Providers, bool AutomaticRewards, string ClaimExpiry, string TradeFee, int ListingHours, string Theme, string ThemeManifest, int Revision=1,string PortalTitle="",bool RegistrationEnabled=true, PortalPolicies? Policies=null, PaymentCatalogSettings? Payments=null,WelcomeSettings? Welcome=null,ProfessionPolicy? Professions=null);
public sealed record PortalPolicies(string RewardTimeZone="UTC", int RewardResetHour=0, int UnstuckCooldownMinutes=1440, bool StoreWeapons=true, bool StoreArmor=true, bool StorePets=true, bool StoreMounts=true, bool TradeEpicItems=true, bool TradeGold=true, bool TradeCharacters=true, int ProfessionTargetSkill=450, bool IncludeSecondaryProfessions=true, bool IncludeDiscoveryRecipes=true, bool ShowArmoryBots=false, int DailyRewardAmount=1);
public sealed record ProviderCredentialUpdate(string ProviderId,string Secret="",bool Clear=false,string WebhookSecret="",bool ClearWebhook=false);
/// <summary>Administrator audit projection.</summary>
public sealed record AuditLine(string Actor, string Action, string Reason, string Result, DateTimeOffset At);
/// <summary>Admin payload is omitted entirely from normal player snapshots.</summary>
public sealed record AdminSnapshot(AdminSettings Settings, CharacterInfo[] Characters, OrderInfo[] Orders, AuditLine[] Audit, int? CharacterCount = null, bool CanManageSettings=true, AdminOperationInfo[]? Operations=null);
public sealed record AdminOperationInfo(string RequestId,string RealmId,string? CharacterId,string Action,string Reason,string Status,string Message,DateTimeOffset At,string? NativeJobId);
/// <summary>One UI bootstrap response from the selected Functions adapter.</summary>
public sealed record PlayerServiceInfo(string Kind, bool Available, string Reason);
public sealed record PortalSnapshot(PortalActor Account, RealmInfo[] Realms, CharacterInfo[] Characters, ProductInfo[] Products, TradeOffer[] Offers, WalletInfo Wallet, RewardInfo Reward, OrderInfo[] Orders, LedgerLine[] Ledger, string CatalogVersion, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AdminSnapshot? Admin = null, string DefaultTheme = "dalaran", PortalRuntime? Runtime = null, PlayerServiceInfo[]? PlayerServices = null);
/// <summary>Typed portal commands. Native supports only explicitly implemented operations.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DemoOperation>))]
public enum DemoOperation { TopUp, SetActivity, ClaimReward, ConfirmQuote, ResolveOrder, Unstuck, SaveSettings, CharacterAction, PreviewTransfer, ValidateTheme, ActivateTheme, ResetDemo, SaveSupportNote, RefreshServiceOrder, CancelServiceOrder, SettleServiceOrder,CancelNativeOperation }
/// <summary>Typed operation payload; account authority is revalidated by Functions.</summary>
public sealed record CommandRequest(string RequestId, DemoOperation Operation, string? RealmId = null, string? CharacterId = null, string? Value = null, string? QuoteId = null, string? Amount = null, string? Reason = null, int? Level = null, FastForwardOptions? FastForward = null, AdminSettings? Settings = null, int? ExpectedRevision = null, RealmCredentialUpdate[]? Credentials=null, ProviderCredentialUpdate[]? ProviderCredentials=null);
/// <summary>Updated state from the selected backend after a command.</summary>
public sealed record CommandResult(string Message, PortalSnapshot Snapshot);
/// <summary>The replaceable backend boundary used by the Web application.</summary>
public interface IPortalBackend
{
    Task<PortalRuntime> GetRuntimeAsync(CancellationToken token = default);
    Task<RegistrationResult> RegisterAsync(RegistrationRequest request, CancellationToken token = default);
    Task<PortalActor> GetSessionAsync(PortalActor actor, CancellationToken token = default);
    Task RevokeSessionAsync(PortalActor actor, CancellationToken token = default);
    Task<DemoLoginResponse> AuthenticateAsync(DemoLoginRequest request, CancellationToken token = default);
    Task<PortalStatus> GetStatusAsync(CancellationToken token = default);
    Task<RealmProbeResult> ProbeRealmsAsync(PortalActor actor, RealmProbeRequest request, CancellationToken token = default);
    Task<PortalSnapshot> GetSnapshotAsync(PortalActor actor, CancellationToken token = default);
    Task<QuoteInfo> CreateQuoteAsync(PortalActor actor, QuoteRequest request, CancellationToken token = default);
    Task<CommandResult> ExecuteAsync(PortalActor actor, CommandRequest request, CancellationToken token = default);
    Task<CharacterInfo[]> SearchCharactersAsync(PortalActor actor, string query, string realm, CancellationToken token = default);
    Task<ArmoryPage> GetArmoryAsync(ArmoryQuery query, CancellationToken token = default);
    Task<ArmoryCharacter?> GetArmoryCharacterAsync(string realm, string id, CancellationToken token = default);
    Task<ItemInfo?> GetItemAsync(string id, CancellationToken token = default);
}
