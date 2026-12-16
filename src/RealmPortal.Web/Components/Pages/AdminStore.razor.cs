using RealmPortal.Contracts;
using Microsoft.AspNetCore.Components;
namespace RealmPortal.Web.Components.Pages;

public partial class AdminStore
{
 private sealed record Result(StoreAdministration? Settings,StoreReviewPage Review,string Message="");
 private StoreAdministration? settings;private StoreReviewPage? review;private StoreReviewProduct? editing;
 private string realm="",message="",defaultPrice="0",triumphPrice="0",frostPrice="0",search="",state="all",priceOverride="",evidence="";
 private bool enabled,disabled,busy,failed;private long generation;private readonly CancellationTokenSource lifetime=new();private CancellationTokenSource? request;
 protected override async Task OnAfterRenderAsync(bool first)
 {
  if(!Session.IsNative||Session.Actor is null||realm==Session.RealmId)return;realm=Session.RealmId;settings=null;review=null;editing=null;search="";state="all";await Reload();
 }
 private void Apply(StoreAdministration value){settings=value;enabled=value.Policy.Enabled;defaultPrice=value.Policy.DefaultPrice;triumphPrice=value.Policy.TriumphPrice;frostPrice=value.Policy.FrostPrice;}
 private StoreQuery Query(int page)=>new(realm,Search:search,Page:page,State:state);
 private Task Reload()=>Run(async(r,q,t)=>new(await Store.GetStoreAdministrationAsync(Session.Actor!,r,t),await Store.GetStoreReviewAsync(Session.Actor!,q,t)),1,true);
 private Task RefreshCatalog()
 {
  var revision=settings!.Policy.Revision;
  return Run(async(r,q,t)=>new(await Store.RefreshStoreAsync(Session.Actor!,r,revision,t),await Store.GetStoreReviewAsync(Session.Actor!,q,t),"A katalógus frissült. Ellenőrizd a forrásokat és az árakat, majd aktiváld a Store-t."),1,true);
 }
 private Task SavePolicy()
 {
  var input=new StorePolicy(enabled,defaultPrice,triumphPrice,frostPrice,settings!.Policy.Revision);
  return Run(async(r,q,t)=>new(await Store.SaveStorePolicyAsync(Session.Actor!,r,input,t),await Store.GetStoreReviewAsync(Session.Actor!,q,t),"A Store beállításai mentve."),1,true);
 }
 private Task SaveItem()
 {
  var input=new StoreItemUpdate(editing!.Product.ItemId,settings!.Policy.Revision,string.IsNullOrWhiteSpace(priceOverride)?null:priceOverride,disabled,evidence);
  return Run(async(r,q,t)=>new(await Store.SaveStoreItemAsync(Session.Actor!,r,input,t),await Store.GetStoreReviewAsync(Session.Actor!,q,t),"A Store-tétel mentve."),review?.Page??1,true);
 }
 private Task Edit(StoreReviewProduct value){editing=value;priceOverride=value.PriceOverride??"";disabled=value.Disabled;evidence=value.SourceEvidence;return Task.CompletedTask;}
 private async Task Search(ChangeEventArgs e){search=e.Value?.ToString()??"";editing=null;await LoadReview(1,250);}
 private async Task State(ChangeEventArgs e){state=e.Value?.ToString()??"all";editing=null;await LoadReview(1);}
 private Task LoadReview(int page,int delay=0)=>Run(async(r,q,t)=>{if(delay>0)await Task.Delay(delay,t);return new(null,await Store.GetStoreReviewAsync(Session.Actor!,q,t));},page);
 private async Task Run(Func<string,StoreQuery,CancellationToken,Task<Result>> action,int page,bool clearEdit=false)
 {
  if(Session.Actor is null)return;request?.Cancel();var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);request=current;var version=++generation;var target=realm;var q=Query(page);busy=true;failed=false;message="";StateHasChanged();
  try
  {
   var result=await action(target,q,current.Token);
   if(current.IsCancellationRequested||version!=generation||target!=realm||target!=Session.RealmId)return;
   if(result.Settings is {} value)Apply(value);review=result.Review;message=result.Message;if(clearEdit)editing=null;
  }
  catch(OperationCanceledException)when(current.IsCancellationRequested){}
  catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException)
  {
   if(version==generation&&!lifetime.IsCancellationRequested&&target==realm){message=e is DemoException d?d.Message:"A Store most nem tölthető be. Próbáld újra.";failed=true;review=null;if(e is DemoException{StatusCode:401})Session.RequireAuthentication();}
  }
  finally{if(ReferenceEquals(request,current)){request=null;busy=false;}current.Dispose();if(!lifetime.IsCancellationRequested)StateHasChanged();}
 }
 public override ValueTask DisposeAsync(){lifetime.Cancel();request?.Cancel();lifetime.Dispose();return base.DisposeAsync();}
}
