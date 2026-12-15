using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public static class AuthEndpoints
{
    public static void MapPortalAuthentication(this WebApplication app)
    {
        app.MapPost("/auth/demo-login",Login).AllowAnonymous().RequireRateLimiting("portal-auth");
        app.MapPost("/auth/login",Login).AllowAnonymous().RequireRateLimiting("portal-auth");
        app.MapPost("/auth/register",Register).AllowAnonymous().RequireRateLimiting("portal-auth");
        app.MapPost("/auth/logout",Logout);
    }
    private static async Task<bool> Antiforgery(HttpContext context,IAntiforgery antiforgery)
    {try{await antiforgery.ValidateRequestAsync(context);return true;}catch(AntiforgeryValidationException){return false;}}
    private static bool RequiresHttps(HttpContext context,IConfiguration configuration)=>configuration.GetValue("Security:SecureCookies",false)&&!context.Request.IsHttps;
    private static async Task<IResult> Login(HttpContext context,IAntiforgery antiforgery,IPortalBackend backend,IPortalProfiles profiles,TranslationCatalog catalog,ILoggerFactory logs,IConfiguration configuration)
    {
        if(!await Antiforgery(context,antiforgery))return Results.BadRequest("Invalid antiforgery token.");
        if(RequiresHttps(context,configuration))return Results.BadRequest("HTTPS required.");
        var form=await context.Request.ReadFormAsync();var admin=form["area"]=="admin";var path=admin?"/admin/login":"/login";
        DemoLoginResponse verified;
        try
        {
            verified=await backend.AuthenticateAsync(new(form["account"].ToString().Trim().ToUpperInvariant(),form["code"].ToString(),admin?"admin":"player",form["password"].ToString(),context.Connection.RemoteIpAddress?.ToString(),form["recoveryCode"].ToString()),context.RequestAborted);
            if(verified.Account is null||verified.Account.IsAdmin!=admin||string.IsNullOrEmpty(verified.Account.AccountId))throw new HttpRequestException("Invalid Functions identity response.");
        }
        catch(DemoException){return Results.LocalRedirect(path+"?error=1");}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException){logs.CreateLogger("PortalLogin").LogWarning(e,"Functions login unavailable");return Results.LocalRedirect(path+"?error=backend");}
        var account=verified.Account;await context.SignOutAsync("PortalPlayer");await context.SignOutAsync("PortalAdmin");var scheme=admin?"PortalAdmin":"PortalPlayer";
        var claims=new List<Claim>{new(ClaimTypes.Name,account.Name),new("AccountId",account.AccountId),new("AuthDomainId",account.AuthDomainId),new("PortalAuth","verified")};
        claims.Add(new("PortalScope",account.SecurityOnly?"enrollment":"full"));
        if(verified.SessionToken is {} access)claims.Add(new("BackendSession",access));else if(admin)claims.Add(new("DemoMfa","passed"));
        if(admin)claims.Add(new(ClaimTypes.Role,"Admin"));
        await context.SignInAsync(scheme,new ClaimsPrincipal(new ClaimsIdentity(claims,scheme)));
        if(!account.SecurityOnly)
        {
            try
            {
                var profile=await profiles.GetProfileAsync(account with{SessionToken=verified.SessionToken},context.RequestAborted);
                if(profile.Revision>0&&catalog.Languages.TryGetValue(profile.Language,out var language))
                    context.Response.Cookies.Append("rp.language",Microsoft.AspNetCore.Localization.CookieRequestCultureProvider.MakeCookieValue(new Microsoft.AspNetCore.Localization.RequestCulture(language.Culture)),new CookieOptions{HttpOnly=true,SameSite=SameSiteMode.Lax,IsEssential=true,Expires=DateTimeOffset.UtcNow.AddYears(1)});
            }
            catch(Exception e)when(e is DemoException or HttpRequestException or TaskCanceledException){logs.CreateLogger("PortalLogin").LogWarning("Saved profile language unavailable; using current language.");}
        }
        return Results.LocalRedirect(account.SecurityOnly?admin?"/admin/security":"/account/security":admin?"/admin":"/account");
    }
    private static async Task<IResult> Register(HttpContext context,IAntiforgery antiforgery,IPortalBackend backend,ILoggerFactory logs,IConfiguration configuration)
    {
        if(!await Antiforgery(context,antiforgery))return Results.BadRequest("Invalid antiforgery token.");
        if(RequiresHttps(context,configuration))return Results.BadRequest("HTTPS required.");
        var form=await context.Request.ReadFormAsync();
        try{var result=await backend.RegisterAsync(new(form["account"].ToString().Trim(),form["password"].ToString(),form["confirmPassword"].ToString(),form["email"].ToString(),context.Connection.RemoteIpAddress?.ToString(),System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),context.RequestAborted);return Results.LocalRedirect(result.PendingEmail?"/register?pending=1":"/login?registered=1");}
        catch(DemoException e){return Results.LocalRedirect("/register?error="+(e.StatusCode==409?"exists":e.StatusCode is 403 or 501?"disabled":"invalid"));}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException){logs.CreateLogger("PortalRegistration").LogWarning(e,"Functions registration unavailable");return Results.LocalRedirect("/register?error=backend");}
    }
    private static async Task<IResult> Logout(HttpContext context,IAntiforgery antiforgery,IPortalBackend backend,ILoggerFactory logs)
    {
        if(!await Antiforgery(context,antiforgery))return Results.BadRequest("Invalid antiforgery token.");
        if(context.User.FindFirstValue("BackendSession") is {} access)
        {
            var user=context.User;
            try{await backend.RevokeSessionAsync(new(user.FindFirstValue("AuthDomainId")??"",user.FindFirstValue("AccountId")??"",user.Identity?.Name??"",user.IsInRole("Admin"),access),context.RequestAborted);}
            catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){logs.CreateLogger("PortalLogout").LogWarning(e,"Backend logout unavailable; clearing local cookies");}
        }
        await context.SignOutAsync("PortalPlayer");await context.SignOutAsync("PortalAdmin");return Results.LocalRedirect("/");
    }
}
