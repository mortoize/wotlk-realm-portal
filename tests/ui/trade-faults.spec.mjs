import {test,expect} from '@playwright/test';
import {createServer,request as forward} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {randomUUID} from 'node:crypto';
import {mkdir} from 'node:fs/promises';

test.setTimeout(60000);
const fn=process.env.FUNCTIONS_URL||'http://127.0.0.1:17811/api/v1';
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const captures='.impeccable/review';
const headers=(id='101')=>({'X-Portal-Service-Key':key,'X-Demo-Account':id,'X-Demo-Role':'player'});
async function fixture(request,run){
 expect(['127.0.0.1','localhost']).toContain(new URL(fn).hostname);
 const runtime=await(await request.get(fn+'/runtime',{headers:headers()})).json();expect(runtime.mode).toBe('dummy');
 await request.post(fn+'/commands',{headers:headers(),data:{requestId:randomUUID(),operation:'ResetDemo'}});
 const state={delay:0,fail:false,loseCreate:false,createIds:[],listingId:null};
 const proxy=createServer(async(req,res)=>{
  if(req.method==='GET'&&new URL(req.url,'http://fixture').pathname==='/api/v1/trade'){
   if(state.delay)await new Promise(r=>setTimeout(r,state.delay));
   if(state.fail){res.writeHead(503,{'content-type':'application/json'});res.end('{"error":"Injected isolated connection failure"}');return;}
  }
  const create=req.method==='POST'&&req.url==='/api/v1/trade/listings';let input='';if(create)req.on('data',x=>input+=x);
  const upstream=forward(new URL(req.url,new URL(fn).origin),{method:req.method,headers:req.headers},reply=>{
   if(create&&state.loseCreate){state.loseCreate=false;let body='';reply.on('data',x=>body+=x);reply.on('end',()=>{state.createIds.push(JSON.parse(input).requestId);state.listingId=JSON.parse(body).listing.id;res.writeHead(503,{'content-type':'application/json'});res.end('{"error":"Injected lost response after effect"}');});}
   else{if(create)reply.on('end',()=>state.createIds.push(JSON.parse(input).requestId));res.writeHead(reply.statusCode,reply.headers);reply.pipe(res);}
  });upstream.on('error',()=>{if(!res.headersSent)res.writeHead(503);res.end();});req.pipe(upstream);
 });
 await new Promise(r=>proxy.listen(0,'127.0.0.1',r));const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:`http://127.0.0.1:${proxy.address().port}/api/`},stdio:['ignore','pipe','pipe']});let diagnostics='';for(const stream of [web.stdout,web.stderr])stream.on('data',x=>diagnostics=(diagnostics+x).slice(-6000));
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await mkdir(captures,{recursive:true});await run({base,state});}
 catch(e){console.log(diagnostics);throw e;}
 finally{web.kill();proxy.closeAllConnections();await new Promise(r=>proxy.close(r));}
}
async function login(page,base,account='TESTACCOUNT'){
 await page.goto(base+'/login');await page.locator('[name=account]').selectOption({label:account});await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto(base+'/trade');await expect(page.locator('.trade-grid')).toBeVisible();
}
async function shot(page,name){await page.setViewportSize({width:390,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:`${captures}/${name}.png`,fullPage:true,animations:'disabled'});}

test('Trade locks filters while loading, clears failed rows and retries the retained query',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);state.delay=2500;await page.getByRole('combobox',{name:'Kategória',exact:true}).selectOption('gold');await expect(page.getByRole('combobox',{name:'Rendezés',exact:true})).toBeDisabled();await expect(page.getByRole('searchbox',{name:'Hirdetés keresése',exact:true})).toBeDisabled();await expect(page.locator('.trade-grid')).toHaveCount(0);await shot(page,'trade-loading-390');
 await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);state.delay=0;state.fail=true;await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.getByRole('alert')).toContainText('A Trade most nem tölthető be');await expect(page.locator('.trade-grid')).toHaveCount(0);await shot(page,'trade-error-390');
 state.fail=false;await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.getByRole('combobox',{name:'Kategória',exact:true})).toHaveValue('gold');await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);
 await page.getByRole('searchbox',{name:'Hirdetés keresése',exact:true}).fill('No such listing');await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.auction-empty')).toBeVisible();await shot(page,'trade-empty-390');
}));

test('Trade wraps a valid long SHARD price and explains disabled item and character purchases',async({page,request})=>fixture(request,async({base})=>{
 const asset=(await(await request.get(fn+'/trade/assets?realm=lady&character=p1',{headers:headers()})).json()).rows.find(x=>x.kind==='item');const policy=await(await request.get(fn+'/trade/policy?realm=lady',{headers:headers()})).json();const price='1'+'0'.repeat(49);
 const created=await request.post(fn+'/trade/listings',{headers:headers(),data:{requestId:randomUUID(),realm:'lady',characterId:'p1',asset:asset.reference,assetRevision:asset.revision,price,policyRevision:policy.revision}});expect(created.status()).toBe(200);const row=(await created.json()).listing;
 try{
  await login(page,base,'FAMILYTEST');await page.getByRole('searchbox',{name:'Hirdetés keresése',exact:true}).fill(row.id);await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);await page.locator('.trade-grid').getByRole('button',{name:'Részletek',exact:true}).click();await expect(page.getByRole('button',{name:'Vásárlás jóváhagyása'})).toBeDisabled();await expect(page.locator('#trade-purchase-blocker')).toContainText('Nincs elegendő elérhető SHARD');await expect(page.locator('.trade-detail')).toContainText(price);await shot(page,'trade-long-price-390');
  await page.context().clearCookies();await login(page,base);await page.getByRole('combobox',{name:'Kategória',exact:true}).selectOption('character');await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);await page.locator('.trade-grid').getByRole('button',{name:'Részletek',exact:true}).first().click();await expect(page.locator('#trade-purchase-blocker')).toContainText('Nincs elegendő elérhető SHARD');await shot(page,'trade-unaffordable-character-390');
  await page.getByRole('combobox',{name:'Kategória',exact:true}).selectOption('item');await expect(page.locator('.trade-detail')).toHaveCount(0);await expect(page.locator('.trade-grid')).toBeVisible();await page.getByRole('searchbox',{name:'Hirdetés keresése',exact:true}).fill('T01');await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);await page.locator('.trade-grid').getByRole('button',{name:'Részletek',exact:true}).click();await page.locator('.trade-detail').getByRole('combobox',{name:'Célkarakter',exact:true}).selectOption('m1');await expect(page.locator('#trade-purchase-blocker')).toContainText('ki kell lépnie');await shot(page,'trade-online-receiver-390');
  for(const lang of ['hu','en','de','es','ru']){await page.locator('select[name=language]').selectOption(lang);await expect(page.locator('html')).toHaveAttribute('lang',lang);await expect(page.locator('.trade-grid')).toBeVisible();await expect(page.locator('.trade-tabs button').first()).toBeEnabled();await shot(page,`trade-lang-${lang}-390`);}
 }finally{await page.locator('select[name=language]').selectOption('hu');await expect(page.locator('html')).toHaveAttribute('lang','hu');await request.post(fn+'/trade/return',{headers:headers(),data:{requestId:randomUUID(),listingId:row.id,revision:row.revision}});}
}));

test('Trade retries a lost create response with the same request and one custody record',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await page.getByRole('button',{name:'Új hirdetés',exact:true}).click();await page.getByRole('combobox',{name:'Eladó karakter',exact:true}).selectOption('p1');await page.getByRole('combobox',{name:'Eladó jószág',exact:true}).selectOption('dummy-item-p1');await page.getByRole('textbox',{name:'Csomagár SHARD-ban',exact:true}).fill('7');state.loseCreate=true;await page.getByRole('button',{name:'Letét és hirdetés jóváhagyása'}).click();await expect(page.getByRole('alert')).toContainText('A válasz nem ismert');await shot(page,'trade-unknown-390');
 await page.getByRole('button',{name:'Előző kérés ellenőrzése'}).click();await expect(page.locator('.trade-detail .tag')).toHaveText('Aktív hirdetés');expect(state.createIds).toHaveLength(2);expect(new Set(state.createIds).size).toBe(1);await expect(page.getByRole('button',{name:'Előző kérés ellenőrzése'})).toHaveCount(0);await page.getByRole('button',{name:'Hirdetés visszavonása',exact:true}).click();await expect(page.locator('.trade-detail .tag')).toHaveText('Visszaadva');
}));
