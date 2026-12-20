using Microsoft.AspNetCore.Components;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Components.Commerce;

public partial class TradeMarket
{
    [Parameter] public bool AdminMode { get; set; }
    private TradePage? page; private TradeDetail? detail; private TradeAssets? assets; private TradePolicy? policy;
    private TradeQuery query = new(""); private string loadedRealm = "", sellCharacter = "", message = "", sourceState="";
    private bool busy, failed, selling; private Func<CancellationToken, Task<TradeDetail>>? pending;
    private readonly CancellationTokenSource lifetime = new();
    private bool Locked => busy || pending is not null;
    private bool Available => page?.Availability is {} a && policy is{} p && (a.Items&&p.Items || a.Gold&&p.Gold || a.Characters&&p.Characters);
    private string SourceState=>Session.OwnCharacters.FirstOrDefault(x=>x.Id==sellCharacter) is{} c?c.Id+":"+c.Revision+":"+c.Online:"";
    private string PurchaseBlocker
    {
        get
        {
            if(detail?.CanBuy!=true)return "";
            if(busy)return "Betöltés…";
            if(pending is not null)return "Előbb az előző kérés eredményét kell újrapróbálni az eredeti azonosítóval.";
            if(Session.Data is not{} snapshot)return "Jelentkezz be újra";
            if(System.Numerics.BigInteger.Parse(snapshot.Wallet.Available)<System.Numerics.BigInteger.Parse(TradeRules.Sum(detail.Listing.Price,detail.Listing.Fee)))return "Nincs elegendő elérhető SHARD.";
            if(detail.Listing.Kind=="character")return "";
            if(Session.Selected is not{} c||c.RealmId!=detail.Listing.Realm)return "Válassz saját célkaraktert ezen a realmen.";
            if(c.IsBot)return "Bot karakter nem lehet a Trade célja.";
            return c.Online?"A célkarakternek ki kell lépnie a világból.":"";
        }
    }
    private (string Key, string Label)[] tabs => AdminMode ? [("admin", "Minden hirdetés")] : [("market", "Piactér"), ("mine", "Saját hirdetések"), ("purchases", "Vásárlásaim")];
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Session.Actor is not null && Session.Data is not null && loadedRealm != Session.RealmId && !busy)
        {
            loadedRealm = Session.RealmId; query = new(loadedRealm, Scope: AdminMode ? "admin" : "market"); page = null; detail = null; assets = null; selling = false; sellCharacter = "";
            var load=Reload();StateHasChanged();await load;StateHasChanged();
        }
        else if(selling&&sellCharacter.Length>0&&!busy&&sourceState!=SourceState)
        {await LoadAssets(sellCharacter);StateHasChanged();}
    }
    private async Task Reload()
    {
        if (Session.Actor is null || busy || lifetime.IsCancellationRequested) return; busy = true;
        try { page = await Backend.GetTradeAsync(Session.Actor, query, lifetime.Token); query = query with { Page = page.Page }; policy = await Backend.GetTradePolicyAsync(Session.Actor, query.Realm, lifetime.Token);if(pending is null&&failed){failed=false;message="";} }
        catch (Exception e) when (e is DemoException or HttpRequestException or TaskCanceledException) { page=null;detail=null;assets=null;policy=null;selling=false;Error(e); }
        finally { busy = false; }
    }
    private void Error(Exception e) { failed = true; message = e is DemoException d ? d.Message : "A Trade most nem tölthető be. Próbáld újra."; if (e is DemoException { StatusCode: 401 }) Session.RequireAuthentication(); }
    private async Task Change(TradeQuery value) { if(busy||lifetime.IsCancellationRequested)return;query = value; detail = null; await Reload(); }
    private Task Scope(string scope) => Change(query with { Scope = scope, Status = "all", Page = 1 });
    private Task Paginate(int number) => Change(query with { Page = number });
    private async Task Select(TradeListing row)
    {
        if (Session.Actor is null || busy || lifetime.IsCancellationRequested) return; busy = true;
        try { detail = await Backend.GetTradeDetailAsync(Session.Actor, row.Id, lifetime.Token); selling = false; }
        catch (Exception e) when (e is DemoException or HttpRequestException or TaskCanceledException) { Error(e); }
        finally { busy = false; }
    }
    private void CloseDetail() => detail = null;
    private void CloseSell() { selling = false; assets = null; sellCharacter = ""; }
    private void NewListing() { selling = true; detail = null; assets = null; sellCharacter = ""; }
    private async Task LoadAssets(string character)
    {
        sellCharacter = character;sourceState=SourceState; assets = null; if (Session.Actor is null || character.Length == 0 || lifetime.IsCancellationRequested) return; busy = true;
        try { assets = await Backend.GetTradeAssetsAsync(Session.Actor, query.Realm, character, lifetime.Token); }
        catch (Exception e) when (e is DemoException or HttpRequestException or TaskCanceledException) { Error(e); }
        finally { busy = false; }
    }
    private Task Create((TradeAsset Asset, string Price, string? Quantity) value)
    {
        var request = new CreateTradeRequest(Guid.NewGuid().ToString("N"), query.Realm, sellCharacter, value.Asset.Reference, value.Asset.Revision, value.Price, policy!.Revision, value.Quantity);
        return Run(t => Backend.CreateTradeAsync(Session.Actor!, request, t));
    }
    private Task Buy()
    {
        if (detail is null) return Task.CompletedTask;
        var request = new BuyTradeRequest(Guid.NewGuid().ToString("N"), detail.Listing.Id, detail.Listing.Revision, detail.Listing.Kind == "character" ? null : Session.CharacterId);
        return Run(t => Backend.BuyTradeAsync(Session.Actor!, request, t));
    }
    private Task Return()
    {
        if (detail is null) return Task.CompletedTask;
        var request = new ReturnTradeRequest(Guid.NewGuid().ToString("N"), detail.Listing.Id, detail.Listing.Revision);
        return Run(t => Backend.ReturnTradeAsync(Session.Actor!, request, t));
    }
    private async Task Run(Func<CancellationToken, Task<TradeDetail>> command)
    {
        if (busy||lifetime.IsCancellationRequested) return; pending = command; busy = true; failed = false; message = "";
        try { detail = await command(lifetime.Token); pending = null; selling = false; message = detail.Message; await Session.RefreshAsync(); }
        catch (DemoException e) { pending = null; Error(e); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { failed = true; message = "A válasz nem ismert. Ellenőrizd az előző kérést az eredeti azonosítóval."; }
        finally { busy = false; }
        await Reload();
    }
    private Task Retry() => pending is {} command ? Run(command) : Reload();
    private async Task SavePolicy(TradePolicyRequest request)
    {
        if (Session.Actor is null || Locked || lifetime.IsCancellationRequested) return; busy = true;
        try { policy = await Backend.SaveTradePolicyAsync(Session.Actor, request, lifetime.Token); message = "A Trade beállításai mentve."; failed = false; }
        catch (Exception e) when (e is DemoException or HttpRequestException or TaskCanceledException) { Error(e); }
        finally { busy = false; }
    }
    public override async ValueTask DisposeAsync() { lifetime.Cancel(); lifetime.Dispose(); await base.DisposeAsync(); }
}
