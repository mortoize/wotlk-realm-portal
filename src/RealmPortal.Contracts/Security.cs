namespace RealmPortal.Contracts;

public sealed record SecurityPolicy(bool AdminTotpRequired=true, bool PlayerTotpRequired=false, bool EmailRequired=false);
public sealed record AccountSecurity(bool TotpEnabled, bool TotpRequired, bool EnrollmentOnly, int RecoveryCodesRemaining, string Email, bool EmailVerified, SecurityPolicy Policy, bool CanManageAccounts=false, string PendingEmail="",DateTimeOffset? PendingEmailExpiresAt=null,bool EmailVerificationAvailable=false);
public enum SecurityAction { BeginTotp, ConfirmTotp, DisableTotp, RegenerateRecovery, VerifyEmail, ChangeEmail, ResetAccountTotp }
public sealed record SecurityCommand(SecurityAction Action, string Password="", string Code="", string ChallengeId="", string Email="", string TargetAccount="", string RecoveryCode="", string Language="hu");
public sealed record TotpEnrollment(string ChallengeId, string Secret, string Uri, string QrSvg, DateTimeOffset ExpiresAt);
public sealed record SecurityResult(string Message, AccountSecurity? Status=null, TotpEnrollment? Enrollment=null, string[]? RecoveryCodes=null);
public sealed record MailTemplate(string Kind, string Language, string Subject, string Text);
public sealed record MailSettings(string Provider="disabled", string Authentication="password", string Host="", int Port=587, string Transport="starttls", string Username="", string FromAddress="", string FromName="", string ReplyTo="", string TenantId="", string ClientId="", string PublicBaseUrl="", bool HasSecret=false, bool Connected=false, long Revision=0, SecurityPolicy? Policy=null, MailTemplate[]? Templates=null);
public sealed record MailSettingsUpdate(MailSettings Settings, string Secret="", bool ClearSecret=false, string RefreshToken="");
public sealed record MailAction(string Action, string Recipient="", string Language="hu", string Kind="verify-email", string Code="", string State="");
public sealed record MailLogEntry(string Id, string Kind, string Recipient, string Status, int Attempts, DateTimeOffset CreatedAt, string Error, bool Synthetic=false, string? Preview=null);
public sealed record MailAdministration(MailSettings Settings, MailLogEntry[] Messages);
public sealed record MailActionResult(string Message, string? AuthorizationUrl=null, string? Preview=null, string? MessageId=null);
public sealed record PublicEmailRequest(string Action, string Account="", string Token="", string Password="", string ConfirmPassword="", string Language="hu", string Code="");
public sealed record SetupCheck(string Key, string State, string Message, bool Required=true);
public sealed record SetupStatus(bool Authorized, bool Complete, string Mode, SetupCheck[] Checks, bool? HasHumanAdmin=null, string NextStep="owner");
public sealed record SetupCommand(string Action, string PublicBaseUrl="", string PortalConnection="", string NativeConnection="", string AuthDatabase="acore_auth", string AuthDomainId="wotlk", string NativeMasterKey="", string BootstrapConnection="", string Account="", string Password="", string ConfirmPassword="", string Email="", string Code="", string ChallengeId="", string PortalTitle="", string Theme="dalaran", string TimeZone="UTC", SetupRealm[]? Realms=null, string PortalSecretsKey="");
public sealed record SetupRealm(int Id, string Name, string Host, int Port, string CharacterDatabase, string WorldDatabase, string SoapHost, int SoapPort=7878, string SoapUsername="", string SoapPassword="");
public sealed record SetupResult(string Message, SetupStatus Status, TotpEnrollment? Enrollment=null, string[]? RecoveryCodes=null);

public interface IPortalSecurity
{
    Task<AccountSecurity> GetSecurityAsync(PortalActor actor, CancellationToken token=default);
    Task<SecurityResult> SecurityAsync(PortalActor actor, SecurityCommand request, CancellationToken token=default);
    Task<MailAdministration> GetMailAsync(PortalActor actor, CancellationToken token=default);
    Task<MailAdministration> SaveMailAsync(PortalActor actor, MailSettingsUpdate request, CancellationToken token=default);
    Task<MailActionResult> MailAsync(PortalActor actor, MailAction request, CancellationToken token=default);
    Task<SecurityResult> PublicEmailAsync(PublicEmailRequest request, CancellationToken token=default);
    Task<SetupStatus> GetSetupAsync(string ownerToken, CancellationToken token=default);
    Task<SetupResult> SetupAsync(string ownerToken, SetupCommand request, CancellationToken token=default);
}
