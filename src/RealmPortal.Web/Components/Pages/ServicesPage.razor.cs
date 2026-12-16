using System.Text.Json;
using Microsoft.AspNetCore.Components;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Components.Pages;

public partial class ServicesPage
{
 [Inject] private IPortalBackend Backend{get;set;}=default!;
 private string kind="ff",catalogRealm="",lastPrice="";
 private PlayerServiceCatalog? catalog;
 private bool catalogError,stateKnown,stateError,checking;
 private FastForwardOptions? ff;
 private ProfessionOptions? profession;
 private readonly CancellationTokenSource lifetime=new();
 private CancellationTokenSource? price;
 private Task? polling;
 private static readonly Dictionary<string,string> choices=new(){["ff"]="Karakter LVLUP · FastForward",["recipes"]="Hiányzó recipe csomag",["profession"]="Profession boost",["rename"]="Névváltoztatás",["customize"]="Kinézet megváltoztatása",["race"]="Race Change",["faction"]="Faction Change",["dm"]="Dungeon Master hozzáférés",["pb"]="Playerbots hozzáférés"};
 private IEnumerable<KeyValuePair<string,string>> Choices=>choices.Where(c=>catalog?.Services.Any(s=>s.Kind==c.Key)==true);
 private string? Unavailable=>catalog?.Services.FirstOrDefault(x=>x.Kind==kind) is {Available:true}?null:catalog?.Services.FirstOrDefault(x=>x.Kind==kind)?.Reason??"Ez a szolgáltatás jelenleg nem érhető el.";
 private string? BlockReason=>kind is "dm" or "pb"||kind=="ff"&&ff?.Mode=="prepare"?null:Session.Selected is not {} c?"Válassz karaktert.":c.Online&&kind is not ("profession" or "recipes")?"Ehhez a művelethez lépj ki a karakterrel a játékból.":c.IsBot?"Ez a művelet játékoskarakterhez használható.":c.PendingServiceFlags!=0?"A karakteren már várakozik karakterváltoztatás. Előbb fejezd be a játékban.":null;
 protected override async Task OnAfterRenderAsync(bool first)
 {
  if(first)polling=Poll();
  if(Session.Actor is null)return;
  if(catalogRealm!=Session.RealmId){catalogRealm=Session.RealmId;catalog=null;stateKnown=!Session.IsNative;ClearPrice();await ReloadCatalog();}
  if(catalog is null||catalogError||Session.Busy)return;
  var request=new QuoteRequest(kind,Session.RealmId,kind is "dm" or "pb"||kind=="ff"&&ff?.Mode=="prepare"?null:Session.CharacterId,FastForward:kind=="ff"?ff:null,Profession:kind is "recipes" or "profession"?profession:null);
  var valid=Unavailable is null&&BlockReason is null&&(!Session.IsNative||stateKnown)&&!(kind=="ff"&&ff is null)&&!(kind is "recipes" or "profession"&&profession is null);
  var fingerprint=JsonSerializer.Serialize(new{request,Revision=Session.Selected?.Revision,valid});
  if(fingerprint==lastPrice&&!(Session.Quote is {} expired&&expired.ExpiresAt<=DateTimeOffset.UtcNow))return;lastPrice=fingerprint;price?.Cancel();Session.ClearQuote();
  if(!valid){StateHasChanged();return;}
  var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);price=current;
  try{await Task.Delay(350,current.Token);await Session.CreateQuoteAsync(request,current.Token,true);}
  catch(OperationCanceledException)when(current.IsCancellationRequested){}
  finally{if(ReferenceEquals(price,current))price=null;current.Dispose();}
 }
 private void ClearPrice(){price?.Cancel();lastPrice="";Session.ClearQuote();}
 private void KindChanged(ChangeEventArgs e){kind=e.Value?.ToString()??"ff";ClearPrice();}
 private void SelectFastForward(FastForwardOptions options){ff=options;ClearPrice();}
 private void SelectProfession(ProfessionOptions? options){profession=options;ClearPrice();}
 private async Task ReloadCatalog()
 {
  if(Session.Actor is null)return;var realm=Session.RealmId;catalogError=false;
  try{var value=await ((IPortalPlayerServices)Backend).GetPlayerServicesAsync(Session.Actor,realm,lifetime.Token);if(realm!=Session.RealmId||lifetime.IsCancellationRequested)return;catalog=value;if(!Choices.Any(x=>x.Key==kind))kind=Choices.FirstOrDefault().Key??"ff";}
  catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){if(!lifetime.IsCancellationRequested&&realm==Session.RealmId)catalogError=true;}
  if(!lifetime.IsCancellationRequested)StateHasChanged();
 }
 private async Task Poll()
 {
  try{while(!lifetime.IsCancellationRequested){if(Session.IsNative&&!Session.Busy&&!checking){checking=true;try{stateKnown=await Session.RefreshCharacterStatesAsync(lifetime.Token);stateError=!stateKnown;}finally{checking=false;}if(!lifetime.IsCancellationRequested)await InvokeAsync(StateHasChanged);}await Task.Delay(5000,lifetime.Token);}}
  catch(OperationCanceledException)when(lifetime.IsCancellationRequested){}
 }
 public override async ValueTask DisposeAsync(){lifetime.Cancel();price?.Cancel();if(polling is not null)await polling;lifetime.Dispose();await base.DisposeAsync();Session.ClearQuote();}
}
