using System.Security.Claims;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public static class SecurityIdentity
{
    public static PortalActor From(ClaimsPrincipal user)=>new(user.FindFirstValue("AuthDomainId")??"",user.FindFirstValue("AccountId")??"",user.Identity?.Name??"",user.IsInRole("Admin"),user.FindFirstValue("BackendSession"),user.FindFirstValue("PortalScope")=="enrollment");
    public static void MapMailOAuth(this WebApplication app)
    {
        app.MapGet("/mail/oauth/callback",async(HttpContext context,IPortalSecurity security)=>
        {
            try{await security.MailAsync(From(context.User),new("oauth-complete",Code:context.Request.Query["code"].ToString(),State:context.Request.Query["state"].ToString()),context.RequestAborted);return Results.LocalRedirect("/admin/mail?oauth=connected");}
            catch(Exception e)when(e is DemoException or HttpRequestException or TaskCanceledException){return Results.LocalRedirect("/admin/mail?oauth=failed");}
        }).RequireAuthorization("PortalAdmin").RequireRateLimiting("portal-auth");
    }
}
