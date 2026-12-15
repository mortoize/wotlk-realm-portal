import {test,expect} from '@playwright/test';
import {createServer} from 'node:http';import {spawn} from 'node:child_process';import {resolve} from 'node:path';
const orderId='0123456789abcdef0123456789abcdef';
async function fixture(request,run){
 const fn=process.env.FUNCTIONS_URL||'http://127.0.0.1:17811/api/v1';const response=await request.get(fn+'/bootstrap',{headers:{'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'101','X-Demo-Role':'player'}});expect(response.status()).toBe(200);const seed=await response.json();const runtime={...seed.runtime,mode:'native',nativeConnections:true,registrationEnabled:false,realms:seed.realms,portalTitle:'Payment test'};const state={starts:[],refreshes:[],loadFailures:0,credited:false,catalogCalls:0};
 const order=()=>({id:orderId,providerId:'dummy',name:'Dummy SHARD-feltöltés',shards:'10',amount:'0.00',currency:'EUR',status:'completed',isTest:true,createdAt:new Date().toISOString()});
 const backend=createServer(async(req,res)=>{let body='';for await(const chunk of req)body+=chunk;const path=req.url.split('?')[0];res.setHeader('content-type','application/json');const wallet={total:state.credited?'10':'0',held:'0',available:state.credited?'10':'0'};const reply=v=>res.end(JSON.stringify(v));
 if(path.endsWith('/runtime'))return reply(runtime);
 if(path.endsWith('/status'))return reply({backend:'RealmPortal.Functions',mode:'native',nativeConnections:true,realms:seed.realms,checkedAt:new Date().toISOString()});
 if(path.endsWith('/auth/login')||path.endsWith('/auth/demo-login'))return reply({account:seed.account,sessionToken:'owned-ui-stub-token'});
 if(path.endsWith('/auth/session'))return reply(seed.account);
 if(path.endsWith('/bootstrap'))return reply({...seed,runtime,wallet});
 if(path.endsWith('/payments/start')){state.starts.push(JSON.parse(body));if(state.starts.length===1){res.statusCode=503;return reply({message:'Provider unavailable'});}state.credited=true;return reply(order());}
 if(path.includes('/payments/refresh/')){state.refreshes.push(path.split('/').at(-1));if(!path.endsWith('/'+orderId)){res.statusCode=404;return reply({message:'A fizetés nem található.'});}state.credited=true;return reply(order());}
 if(path.endsWith('/payments')){state.catalogCalls++;if(state.loadFailures-->0){res.statusCode=503;return reply({message:'Provider unavailable'});}return reply({currency:'EUR',packages:[],methods:[{id:'dummy',name:'Dummy',isTest:true}],wallet,ledger:[],orders:state.credited?[order()]:state.starts.length?[{...order(),status:'creating'}]:[]});}
 res.statusCode=404;reply({message:'Unexpected stub path'});
 });await new Promise(r=>backend.listen(0,'127.0.0.1',r));const backendUrl=`http://127.0.0.1:${backend.address().port}/api/`;
 const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll')],{cwd:resolve('src/RealmPortal.Web'),env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',ASPNETCORE_URLS:base,Backend__Mode:'Http',Backend__BaseUrl:backendUrl},stdio:'ignore',windowsHide:true});
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await run({base,state});}
 finally{web.kill();backend.closeAllConnections();await new Promise(r=>backend.close(r));}
}
async function login(page,base){await page.goto(base+'/login');await page.locator('[name=account]').fill('TESTACCOUNT');await page.locator('[name=password]').fill('stub-password');await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}

test('NativeWalletRetainsRequestAfterProvider503',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await page.goto(base+'/wallet');const start=page.getByRole('button',{name:'SHARD hozzáadása',exact:true});await expect(start).toBeVisible();await expect(page.getByRole('alert')).toHaveCount(0);expect(state.refreshes).toEqual([]);await start.click();await expect(page.getByRole('alert')).toContainText('A szolgáltatás jelenleg nem érhető el. Próbáld újra később.');await expect(start).toBeDisabled();await expect(page.getByLabel('SHARD mennyisége',{exact:true})).toBeDisabled();await page.screenshot({path:'artifacts/wallet-provider-503.png',fullPage:true});await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.getByRole('status')).toContainText('A SHARD-jóváírás megtörtént.');await expect(start).toBeEnabled();expect(state.starts).toHaveLength(2);expect(state.starts[1]).toEqual(state.starts[0]);await expect(page.locator('.summary-grid strong').first()).toHaveText('10 SHARD');
 await page.goto(base+'/wallet?order='+orderId);await expect(page.getByRole('status')).toContainText('A SHARD-jóváírás megtörtént.');expect(state.refreshes).toEqual([orderId]);expect(state.starts).toHaveLength(2);await expect(page.getByRole('alert')).toHaveCount(0);await page.screenshot({path:'artifacts/wallet-explicit-return.png',fullPage:true});
}));
test('NativeWalletInitialFailureOffersRetryWithoutPerpetualLoading',async({page,request})=>fixture(request,async({base,state})=>{
 state.loadFailures=1;await login(page,base);await page.goto(base+'/wallet');await expect(page.getByRole('alert')).toContainText('A szolgáltatás jelenleg nem érhető el. Próbáld újra később.');await expect(page.getByRole('status')).toHaveCount(0);await expect(page.getByRole('button',{name:'Újrapróbálás',exact:true})).toBeEnabled();await page.screenshot({path:'artifacts/wallet-initial-error.png',fullPage:true});await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.locator('.summary-grid strong').first()).toHaveText('0 SHARD');await expect(page.getByRole('alert')).toHaveCount(0);await expect(page.getByRole('status')).toHaveCount(0);expect(state.catalogCalls).toBe(2);expect(state.starts).toEqual([]);expect(state.refreshes).toEqual([]);await page.screenshot({path:'artifacts/wallet-initial-recovered.png',fullPage:true});
}));


test('NativeWalletResumesCreatingDummyOrderAfterReloadWithoutNewPurchase',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await page.goto(base+'/wallet');await page.getByRole('button',{name:'SHARD hozzáadása',exact:true}).click();await expect(page.getByRole('alert')).toBeVisible();expect(state.starts).toHaveLength(1);await page.reload();await expect(page.locator('.payment-order')).toContainText('Fizetés létrehozása');await page.getByRole('button',{name:'Állapot ellenőrzése',exact:true}).click();await expect(page.locator('.summary-grid strong').first()).toHaveText('10 SHARD');await expect(page.locator('.payment-order')).toContainText('Jóváírva');expect(state.refreshes).toEqual([orderId]);expect(state.starts).toHaveLength(1);await expect(page.getByRole('alert')).toHaveCount(0);
}));
