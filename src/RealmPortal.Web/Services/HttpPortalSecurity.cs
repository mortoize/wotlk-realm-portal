using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend:IPortalProfiles
{
    public Task<AccountProfile> GetProfileAsync(PortalActor a,CancellationToken t=default)=>Send<AccountProfile>("v1/profile",a,token:t);
    public Task<AccountProfile> SaveProfileAsync(PortalActor a,AccountProfile q,CancellationToken t=default)=>Send<AccountProfile>("v1/profile",a,q,t);
    public Task<AccountSecurity> GetSecurityAsync(PortalActor a,CancellationToken t=default)=>Send<AccountSecurity>("v1/security",a,token:t);
    public Task<SecurityResult> SecurityAsync(PortalActor a,SecurityCommand q,CancellationToken t=default)=>Send<SecurityResult>("v1/security/actions",a,q,t);
    public Task<MailAdministration> GetMailAsync(PortalActor a,CancellationToken t=default)=>Send<MailAdministration>("v1/security/mail",a,token:t);
    public Task<MailAdministration> SaveMailAsync(PortalActor a,MailSettingsUpdate q,CancellationToken t=default)=>Send<MailAdministration>("v1/security/mail/settings",a,q,t);
    public Task<MailActionResult> MailAsync(PortalActor a,MailAction q,CancellationToken t=default)=>Send<MailActionResult>("v1/security/mail/actions",a,q,t);
    public Task<SecurityResult> PublicEmailAsync(PublicEmailRequest q,CancellationToken t=default)=>Send<SecurityResult>("v1/security/email",payload:q,token:t);
    public Task<SetupStatus> GetSetupAsync(string owner,CancellationToken t=default)=>Send<SetupStatus>("v1/setup",token:t,ownerToken:owner);
    public Task<SetupResult> SetupAsync(string owner,SetupCommand q,CancellationToken t=default)=>Send<SetupResult>("v1/setup",payload:q,token:t,ownerToken:owner);
}
