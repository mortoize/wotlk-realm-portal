using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Components.Commerce;

public partial class NativeStoreView
{
 private StoreSetPage? sets;private StoreSetProduct? selectedSet;private bool showSets;
 private int CurrentPage=>(showSets?sets?.Page:page?.Page)??1;private int Pages=>(showSets?sets?.Pages:page?.Pages)??1;
 private StoreQuery query=new("");private StorePage? page;private StoreProduct? selected;
 private bool loading,error,stateKnown,stateError,checking,rangeError,quoteFailed;private string loadedTarget="",lastPrice="";
 private readonly CancellationTokenSource lifetime=new();private CancellationTokenSource? request,price;
 private long generation;private Task? polling;
 protected override async Task OnAfterRenderAsync(bool first)
 {
  if(Session.Actor is null||lifetime.IsCancellationRequested)return;
  var target=Session.RealmId+":"+Session.CharacterId;
  if(loadedTarget!=target)
  {
   loadedTarget=target;selected=null;selectedSet=null;ClearPrice();stateKnown=false;
   await Load(query with{RealmId=Session.RealmId,CharacterId=Session.CharacterId,Page=1});polling??=Poll();return;
  }
  if(loading||checking||Session.Busy||!stateKnown)return;
  var valid=(showSets?selectedSet is {CanBuy:true}:selected is {CanBuy:true}&&page is {Enabled:true})&&Session.Selected is {Online:false}&&!error;
  var fingerprint=JsonSerializer.Serialize(new{target,Item=showSets?selectedSet?.Definition.Id:selected?.ItemId.ToString(),Price=showSets?selectedSet?.Price:selected?.Price,Catalog=showSets?selectedSet?.CatalogVersion:page?.CatalogVersion,SetRevision=selectedSet?.Definition.Revision,Policy=showSets?selectedSet?.PolicyRevision:page?.PolicyRevision,Revision=Session.Selected?.Revision,valid});
  if(lastPrice==fingerprint&&!(Session.Quote is {} q&&q.ExpiresAt<=DateTimeOffset.UtcNow))return;
  lastPrice=fingerprint;price?.Cancel();Session.ClearQuote();if(!valid)return;
  var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);price=current;
  try{await Task.Delay(250,current.Token);await Session.CreateQuoteAsync(new(showSets?"store-set":"store",Session.RealmId,Session.CharacterId,showSets?selectedSet!.Definition.Id:selected!.ItemId.ToString(System.Globalization.CultureInfo.InvariantCulture)),current.Token,true);if(!current.IsCancellationRequested&&ReferenceEquals(price,current))quoteFailed=Session.Quote is null&&Session.Error;}
  catch(OperationCanceledException)when(current.IsCancellationRequested){}
  finally{if(ReferenceEquals(price,current))price=null;current.Dispose();}
 }
 private void ClearPrice(){price?.Cancel();lastPrice="";quoteFailed=false;Session.ClearQuote();}
 private void RetryPrice(){ClearPrice();StateHasChanged();}
 private Task SetMode(bool value){showSets=value;return Filter(new(Session.RealmId,CharacterId:Session.CharacterId));}
 private Task Taxon(string value){showSets=false;return Filter(query with{Taxon=value,Category="all"});}
 private Task SelectSet(StoreSetProduct product){selectedSet=product;selected=null;ClearPrice();return Task.CompletedTask;}
 private Task Select(StoreProduct product){selected=product;selectedSet=null;ClearPrice();return Task.CompletedTask;}
 private Task Filter(StoreQuery value){selected=null;selectedSet=null;ClearPrice();return Load(value with{RealmId=Session.RealmId,CharacterId=Session.CharacterId,Page=1},value.Search!=query.Search?250:0);}
 private Task Retry()=>Load(query);
 private async Task Load(StoreQuery value,int delay=0)
 {
  if(Session.Actor is null)return;request?.Cancel();var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);request=current;var version=++generation;
  query=value;rangeError=value.MinItemLevel is <0 or >999||value.MaxItemLevel is <0 or >999||(value.MinItemLevel??0)>(value.MaxItemLevel??999);loading=!rangeError;error=false;if(!checking||rangeError){page=null;sets=null;}
  if(rangeError){selected=null;selectedSet=null;ClearPrice();request=null;current.Dispose();StateHasChanged();return;}StateHasChanged();
  try
  {
   if(delay>0)await Task.Delay(delay,current.Token);
   StorePage? result=null;StoreSetPage? bundles=null;
   if(showSets)bundles=await Editor.GetStoreSetsAsync(Session.Actor,value,token:current.Token);else result=await Store.GetStoreAsync(Session.Actor,value,current.Token);
   if(version!=generation||current.IsCancellationRequested||value.RealmId!=Session.RealmId||value.CharacterId!=Session.CharacterId)return;
   page=result;sets=bundles;query=value with{Page=(bundles?.Page??result?.Page)??1};
   if(selected is {} old){selected=result?.Rows.FirstOrDefault(x=>x.ItemId==old.ItemId);if(selected is null||!selected.CanBuy)ClearPrice();}
   if(selectedSet is {} oldSet){selectedSet=bundles?.Rows.FirstOrDefault(x=>x.Definition.Id==oldSet.Definition.Id);if(selectedSet is null||!selectedSet.CanBuy)ClearPrice();}
  }
  catch(OperationCanceledException)when(current.IsCancellationRequested){}
  catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException)
  {
   if(version==generation&&!lifetime.IsCancellationRequested){error=true;page=null;sets=null;selected=null;selectedSet=null;ClearPrice();if(e is DemoException{StatusCode:401})Session.RequireAuthentication();}
  }
  finally{if(ReferenceEquals(request,current)){request=null;loading=false;}current.Dispose();if(!lifetime.IsCancellationRequested)StateHasChanged();}
 }
 private async Task Poll()
 {
  try
  {
   while(!lifetime.IsCancellationRequested)
   {
    if(Session.Actor is not null&&!Session.Busy&&!loading&&!checking)
    {
     checking=true;StateHasChanged();
     try{stateKnown=await Session.RefreshCharacterStatesAsync(lifetime.Token);stateError=!stateKnown;if(!stateKnown)ClearPrice();else if(query.RealmId==Session.RealmId&&query.CharacterId==Session.CharacterId)await Load(query);}
     finally{checking=false;}
     if(!lifetime.IsCancellationRequested)StateHasChanged();
    }
    await Task.Delay(5000,lifetime.Token);
   }
  }
  catch(OperationCanceledException)when(lifetime.IsCancellationRequested){}
 }
 public override async ValueTask DisposeAsync(){lifetime.Cancel();request?.Cancel();price?.Cancel();if(polling is not null)await polling;lifetime.Dispose();Session.ClearQuote();await base.DisposeAsync();}
}
