using Microsoft.AspNetCore.Components;
using RealmPortal.Contracts;

namespace RealmPortal.Web.Services;

public abstract class AdminSettingsEditor : PortalPage
{
    [Parameter, EditorRequired]
    public AdminSettings Settings { get; set; } = default!;
}
