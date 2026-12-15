using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;
namespace RealmPortal.Native;

public interface IAccountProfileStore
{
    Task<AccountProfile> GetAsync(string key,CancellationToken token);
    Task<AccountProfile> SaveAsync(string key,AccountProfile profile,CancellationToken token);
}
public sealed class AccountProfileService(IGameSecurityStore accounts,IAccountProfileStore store):IPortalProfiles
{
    private async Task<string> Key(PortalActor actor,CancellationToken token)
    {
        if(actor.SecurityOnly)throw new DemoException("Előbb fejezd be a TOTP párosítását.",403);
        var a=await accounts.FindIdAsync(actor.AccountId,token);
        if(a is null||a.Domain!=actor.AuthDomainId||a.Blocked||a.Technical||a.Key.Length>128)throw new DemoException("A profil nem érhető el.",403);
        return a.Key;
    }
    public async Task<AccountProfile> GetProfileAsync(PortalActor actor,CancellationToken token=default)=>await store.GetAsync(await Key(actor,token),token);
    public async Task<AccountProfile> SaveProfileAsync(PortalActor actor,AccountProfile profile,CancellationToken token=default)
    {
        var key=await Key(actor,token);var name=profile.DisplayName.Trim();var bio=profile.Bio.Trim();
        if(name.Length>60||name.Any(char.IsControl)||bio.Length>500||bio.Any(c=>char.IsControl(c)&&c is not ('\r' or '\n' or '\t'))||profile.Language is not ("hu" or "en" or "de" or "es" or "ru")||profile.Revision<0)
            throw new DemoException("Ellenőrizd a profil nevét, bemutatkozását és nyelvét.");
        ValidateAvatar(profile.Avatar);
        return await store.SaveAsync(key,profile with{DisplayName=name,Bio=bio},token);
    }
    // Avatars are private image data, never URLs, SVG, HTML or executable uploads.
    // The browser re-encodes to JPEG; verify the envelope, dimensions and final marker again here.
    public static void ValidateAvatar(string avatar)
    {
        if(avatar.Length==0)return;
        const string prefix="data:image/jpeg;base64,";
        if(!avatar.StartsWith(prefix,StringComparison.Ordinal)||avatar.Length>180000)throw BadAvatar();
        byte[] image;try{image=Convert.FromBase64String(avatar[prefix.Length..]);}catch(FormatException){throw BadAvatar();}
        if(image.Length<16||image[0]!=255||image[1]!=216||image[^2]!=255||image[^1]!=217)throw BadAvatar();
        var found=false;var scan=false;
        for(var i=2;i+4<image.Length;)
        {
            if(image[i++]!=255)throw BadAvatar();while(i<image.Length&&image[i]==255)i++;
            if(i>=image.Length)throw BadAvatar();var marker=image[i++];if(marker==0xda){scan=true;break;}
            if(marker is 0xd8 or 0xd9 or >=0xd0 and <=0xd7)continue;
            if(i+2>image.Length)throw BadAvatar();var length=BinaryPrimitives.ReadUInt16BigEndian(image.AsSpan(i,2));
            if(length<2||i+length>image.Length)throw BadAvatar();
            if(marker is 0xc0 or 0xc1 or 0xc2)
            {if(length<8)throw BadAvatar();var height=BinaryPrimitives.ReadUInt16BigEndian(image.AsSpan(i+3,2));var width=BinaryPrimitives.ReadUInt16BigEndian(image.AsSpan(i+5,2));if(width is <1 or >256||height is <1 or >256)throw BadAvatar();found=true;}
            i+=length;
        }
        if(!found||!scan)throw BadAvatar();
    }
    private static DemoException BadAvatar()=>new("Az avatar legfeljebb 256 × 256 képpontos JPEG lehet. Válassz másik képet.");
}
public sealed class MemoryAccountProfileStore:IAccountProfileStore
{
    private readonly Dictionary<string,AccountProfile> profiles=new();private readonly object gate=new();
    public Task<AccountProfile> GetAsync(string key,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(profiles.GetValueOrDefault(key,new()));}
    public Task<AccountProfile> SaveAsync(string key,AccountProfile value,CancellationToken token)
    {token.ThrowIfCancellationRequested();lock(gate){var current=profiles.GetValueOrDefault(key,new());if(current.Revision!=value.Revision)throw new DemoException("A profil időközben változott. Töltsd újra.",409);var next=value with{Revision=current.Revision+1};profiles[key]=next;return Task.FromResult(next);}}
}
public sealed class MySqlAccountProfileStore(Func<PortalDataOptions> options):IAccountProfileStore
{
    private PortalDbContext Context(){var o=options();return new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(Version.Parse(o.ServerVersion))).Options);}
    public async Task<AccountProfile> GetAsync(string key,CancellationToken token)
    {await using var db=Context();return (await db.Profiles.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==key,token))?.Value()??new();}
    public async Task<AccountProfile> SaveAsync(string key,AccountProfile value,CancellationToken token)
    {
        await using var db=Context();var row=await db.Profiles.SingleOrDefaultAsync(x=>x.Id==key,token);
        if((row?.Revision??0)!=value.Revision)throw Conflict();
        if(row is null){row=new(){Id=key};db.Profiles.Add(row);}
        row.DisplayName=value.DisplayName;row.Bio=value.Bio;row.Language=value.Language;row.Avatar=value.Avatar;row.Revision++;
        try{await db.SaveChangesAsync(token);}catch(DbUpdateConcurrencyException){throw Conflict();}catch(DbUpdateException e)when(e.InnerException is MySqlException{Number:1062}){throw Conflict();}
        return row.Value();
    }
    private static DemoException Conflict()=>new("A profil időközben változott. Töltsd újra.",409);
}
public sealed class AccountProfileRow
{
    public string Id{get;set;}="";public string DisplayName{get;set;}="";public string Bio{get;set;}="";public string Language{get;set;}="hu";public string Avatar{get;set;}="";public long Revision{get;set;}
    public AccountProfile Value()=>new(DisplayName,Bio,Language,Avatar,Revision);
}
