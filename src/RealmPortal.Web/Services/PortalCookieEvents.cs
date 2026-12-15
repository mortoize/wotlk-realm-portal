using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed class PortalCookieEvents(IPortalBackend backend,ILogger<PortalCookieEvents> logger):CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if(context.Principal?.FindFirstValue("BackendSession") is not {} access)return;
        var user=context.Principal;
        var actor=new PortalActor(user.FindFirstValue("AuthDomainId")??"",user.FindFirstValue("AccountId")??"",user.Identity?.Name??"",user.IsInRole("Admin"),access);
        try{var current=await backend.GetSessionAsync(actor,context.HttpContext.RequestAborted);if(current.AccountId!=actor.AccountId||current.AuthDomainId!=actor.AuthDomainId||current.IsAdmin!=actor.IsAdmin){context.RejectPrincipal();await context.HttpContext.SignOutAsync(context.Scheme.Name);}else if(user.FindFirstValue("PortalScope")!=(current.SecurityOnly?"enrollment":"full")){var identity=(ClaimsIdentity)user.Identity!;foreach(var claim in identity.FindAll("PortalScope").ToArray())identity.RemoveClaim(claim);identity.AddClaim(new("PortalScope",current.SecurityOnly?"enrollment":"full"));context.ShouldRenew=true;}}
        catch(DemoException e)when(e.StatusCode is 401 or 403){context.RejectPrincipal();await context.HttpContext.SignOutAsync(context.Scheme.Name);}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){logger.LogWarning(e,"Portal session validation unavailable");context.RejectPrincipal();}
    }
}
