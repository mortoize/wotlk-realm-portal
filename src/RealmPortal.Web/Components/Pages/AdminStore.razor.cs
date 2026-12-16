using RealmPortal.Contracts;
using Microsoft.AspNetCore.Components;
namespace RealmPortal.Web.Components.Pages;
public partial class AdminStore
{
 private static readonly Dictionary<string,string> tabs=new(){["rules"]="Szabályok és árak",["catalog"]="Katalógus",["sets"]="Item szettek"};
 private StoreAdministration? settings;private StoreReviewPage? review;
 private StoreRule? rule;private StorePolicyPreview? policyPreview;private StoreSetPage? sets;private StoreSetDefinition? setDraft;private StoreSetProduct? setPreview;
 private StoreQuery query=new("");private string realm="",message="",tab="rules",setSearch="";
 private bool previewBusy;private string previewError="";private StoreRule? lastPreviewDraft;private CancellationTokenSource? priceRequest;private long priceGeneration;
 private bool busy,failed;private long generation;private readonly CancellationTokenSource lifetime=new();private CancellationTokenSource? request;
 private bool EditingRule=>tab=="rules"&&rule is not null;
 private void BackToRules(){ClearPricePreview();rule=null;}
 private int[] AllowedQualities=>Rules.Where(x=>x.Enabled&&x.Include).SelectMany(x=>x.Qualities??[4,5,6,7]).Distinct().Order().ToArray();
 private StoreRule[] Rules=>settings?.Policy.Rules??[StoreTaxonomy.DefaultRule];
 protected override async Task OnAfterRenderAsync(bool first)
 {
  if(!Session.IsNative||Session.Actor is null||realm==Session.RealmId)return;
  realm=Session.RealmId;settings=null;review=null;rule=null;sets=null;setDraft=null;setPreview=null;policyPreview=null;query=new(realm);setSearch="";await Reload();
 }
 private Task Reload(){ClearPricePreview();return Run((r,t)=>Store.GetStoreAdministrationAsync(Session.Actor!,r,t),value=>{settings=value;rule=null;policyPreview=null;},"",()=>ChangeTab(tab));}
 private Task RefreshCatalog(){ClearPricePreview();var rev=settings!.Policy.Revision;return Run((r,t)=>Store.RefreshStoreAsync(Session.Actor!,r,rev,t),v=>{settings=v;rule=null;review=null;sets=null;policyPreview=null;},"A katalógus a mentett szabályok szerint frissült. A Store újra bekapcsolható.");}
 private Task SavePolicy(StorePolicy input){ClearPricePreview();return Run((r,t)=>Store.SaveStorePolicyAsync(Session.Actor!,r,input,t),v=>{settings=v;rule=null;policyPreview=null;},"A Store beállításai mentve.");}
 private void NewRule(){ClearPricePreview();rule=new(Guid.NewGuid().ToString("N"),"",Categories:["weapon","armor"],Sources:StoreTaxonomy.Sources,PriceMode:"relative-ilvl",Value:settings?.Policy.DefaultPrice is { } p&&p!="0"?p:"10");}
 private void EditRule(StoreRule value){ClearPricePreview();rule=value;}
 private StorePolicy WithRule(StoreRule value)=>settings!.Policy with{Rules=Rules.Any(x=>x.Id==value.Id)?Rules.Select(x=>x.Id==value.Id?value:x).ToArray():Rules.Append(value).ToArray()};
 private Task SaveRule(StoreRule value)=>SavePolicy(WithRule(value));
 private void ClearPricePreview(){priceRequest?.Cancel();priceRequest=null;priceGeneration++;previewBusy=false;policyPreview=null;previewError="";lastPreviewDraft=null;}
 private Task RetryPreview()=>DraftChanged(lastPreviewDraft);
 private async Task DraftChanged(StoreRule? draft)
 {
  ClearPricePreview();lastPreviewDraft=draft;if(draft is null||Session.Actor is not {} actor||settings is null)return;
  var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);priceRequest=current;var token=current.Token;var version=priceGeneration;var target=realm;var selected=rule?.Id;var input=WithRule(draft);previewBusy=true;StateHasChanged();
  try{await Task.Delay(300,token);var value=await Editor.PreviewStorePolicyAsync(actor,target,input,token);if(!token.IsCancellationRequested&&version==priceGeneration&&target==realm&&target==Session.RealmId&&selected==rule?.Id)policyPreview=value;}
  catch(OperationCanceledException)when(token.IsCancellationRequested){}
  catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){if(!token.IsCancellationRequested&&version==priceGeneration){previewError=e is DemoException d?d.Message:"Az árelőnézet nem érhető el. Próbáld újra.";if(e is DemoException{StatusCode:401})Session.RequireAuthentication();}}
  finally{if(ReferenceEquals(priceRequest,current)){priceRequest=null;previewBusy=false;}current.Dispose();if(!lifetime.IsCancellationRequested)StateHasChanged();}
 }

 private Task DeleteRule()=>SavePolicy(settings!.Policy with{Rules=Rules.Where(x=>x.Id!=rule!.Id).ToArray()});
 private Task MoveRule((string Id,int Delta) move){var list=Rules.ToList();var from=list.FindIndex(x=>x.Id==move.Id);var to=from+move.Delta;if(from<0||to<0||to>=list.Count)return Task.CompletedTask;(list[from],list[to])=(list[to],list[from]);return SavePolicy(settings!.Policy with{Rules=list.ToArray()});}
 private Task ChangeTab(string value){if(value!="rules")ClearPricePreview();tab=value;return value switch{"catalog"=>LoadReview(1),"sets"=>LoadSets(1),_=>Task.CompletedTask};}
 private Task Filter(StoreQuery value){var delay=query.Search!=value.Search?250:0;query=value with{RealmId=realm,Page=1};return LoadReview(1,delay);}
 private Task Taxon(string value)=>Filter(query with{Taxon=value,Category="all"});
 private Task LoadReview(int page,int delay=0){var q=query with{Page=page};return Run(async(_,t)=>{if(delay>0)await Task.Delay(delay,t);return await Store.GetStoreReviewAsync(Session.Actor!,q,t);},v=>{review=v;query=q with{Page=v.Page};});}
 private Task SearchSets(string value){setSearch=value;return LoadSets(1,250);}
 private Task LoadSets(int page,int delay=0){var q=new StoreQuery(realm,Search:setSearch,Page:page);return Run(async(_,t)=>{if(delay>0)await Task.Delay(delay,t);return await Editor.GetStoreSetsAsync(Session.Actor!,q,true,t);},v=>sets=v);}
 private void NewSet(){setDraft=new(Guid.NewGuid().ToString("N"),"");setPreview=null;}
 private void EditSet(StoreSetProduct value){setDraft=value.Definition;setPreview=value;}
 private Task PreviewSet(StoreSetDefinition input)=>Run((r,t)=>Editor.PreviewStoreSetAsync(Session.Actor!,r,input,t),v=>{setDraft=input;setPreview=v;});
 private Task SaveSet(StoreSetDefinition input)=>Run((r,t)=>Editor.SaveStoreSetAsync(Session.Actor!,r,input,t),v=>{setDraft=v;setPreview=null;},"A szett mentve.",()=>LoadSets(sets?.Page??1));
 private Task DeleteSet(){var input=new StoreSetDelete(setDraft!.Id,setDraft.Revision);return Run(async(r,t)=>{await Editor.DeleteStoreSetAsync(Session.Actor!,r,input,t);return true;},_=>{setDraft=null;setPreview=null;},"A szett törölve.",()=>LoadSets(sets?.Page??1));}
 private Task ImportFf(StoreFfImport input)=>Run((r,t)=>Editor.ImportStoreFfAsync(Session.Actor!,r,input,t),v=>{setDraft=v;setPreview=null;},"Az FF gearterv szerkeszthető piszkozatként betöltve. Ellenőrizd az itemeket és az árat, majd mentsd a szettet.");
 private async Task Run<T>(Func<string,CancellationToken,Task<T>> action,Action<T> apply,string success="",Func<Task>? after=null)
 {
  if(Session.Actor is null)return;request?.Cancel();var current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);request=current;var version=++generation;var target=realm;busy=true;failed=false;message="";StateHasChanged();var done=false;
  try{var result=await action(target,current.Token);if(current.IsCancellationRequested||version!=generation||target!=realm||target!=Session.RealmId)return;apply(result);message=success;done=true;}
  catch(OperationCanceledException)when(current.IsCancellationRequested){}
  catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){if(version==generation&&!lifetime.IsCancellationRequested&&target==realm){message=e is DemoException d?d.Message:"A Store most nem tölthető be. Próbáld újra.";failed=true;if(e is DemoException{StatusCode:401})Session.RequireAuthentication();}}
  finally{if(ReferenceEquals(request,current)){request=null;busy=false;}current.Dispose();if(!lifetime.IsCancellationRequested)StateHasChanged();}
  if(done&&version==generation&&after is not null){var saved=message;await after();if(!failed)message=saved;}
 }
 public override ValueTask DisposeAsync(){lifetime.Cancel();request?.Cancel();priceRequest?.Cancel();lifetime.Dispose();return base.DisposeAsync();}
}
