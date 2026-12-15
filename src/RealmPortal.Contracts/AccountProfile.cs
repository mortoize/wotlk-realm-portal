namespace RealmPortal.Contracts;

public sealed record AccountProfile(string DisplayName="",string Bio="",string Language="hu",string Avatar="",long Revision=0);
public interface IPortalProfiles
{
    Task<AccountProfile> GetProfileAsync(PortalActor actor,CancellationToken token=default);
    Task<AccountProfile> SaveProfileAsync(PortalActor actor,AccountProfile profile,CancellationToken token=default);
}
