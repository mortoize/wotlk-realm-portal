import {test,expect} from '@playwright/test';
import {createServer} from 'node:http';import {spawn} from 'node:child_process';import {resolve} from 'node:path';

test('NativeWalletRetainsRequestAfterProvider503',async({page,request})=>{
 const fn=process.env.FUNCTIONS_URL||'http://127.0.0.1:17811/api/v1';const response=await request.get(fn+'/bootstrap',{headers:{'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'101','X-Demo-Role':'player'}});expect(response.status()).toBe(200);const seed=await response.json();const runtime={...seed.runtime,mode:'native',nativeConnections:true,registrationEnabled:false,realms:seed.realms,portalTitle:'Payment test'};const attempts=[];let credited=false;
 const backend=createServer(async(req,res)=>{let body='';for await(const chunk of req)body+=chunk;const path=req.url.split('?')[0];res.setHeader('content-type','application/json');const wallet={total:credited?'10':'0',held:'0',available:credited?'10':'0'};
 const reply=v=>res.end(JSON.stringify(v));
 if(path.endsWith('/runtime'))return reply(runtime);
 if(path.endsWith('/status'))return reply({backend:'RealmPortal.Functions',mode:'native',nativeConnections:true,realms:seed.realms,checkedAt:new Date().toISOString()});
 if((path.endsWith('/auth/login')||path.endsWith('/auth/demo-login')))return reply({account:seed.account,sessionToken:'owned-ui-stub-token'});
 if(path.endsWith('/auth/session'))return reply(seed.account);
 if(path.endsWith('/bootstrap'))return reply({...seed,runtime,wallet});
 if(path.endsWith('/payments/start')){attempts.push(JSON.parse(body));if(attempts.length===1){res.statusCode=503;return reply({message:'A fizetési szolgáltató jelenleg nem érhető el.'});}credited=true;return reply({id:'0123456789abcdef0123456789abcdef',providerId:'dummy',name:'Dummy SHARD-feltöltés',shards:'10',amount:'0.00',currency:'EUR',status:'completed',isTest:true,createdAt:new Date().toISOString()});}
 if(path.endsWith('/payments'))return reply({currency:'EUR',packages:[],methods:[{id:'dummy',name:'Dummy',isTest:true}],wallet,ledger:[],orders:[]});
 res.statusCode=404;reply({message:'Unexpected stub path'});
 });await new Promise(r=>backend.listen(0,'127.0.0.1',r));const backendUrl=`http://127.0.0.1:${backend.address().port}/api/`;
 const portProbe=createServer();await new Promise(r=>portProbe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${portProbe.address().port}`;await new Promise(r=>portProbe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll')],{cwd:resolve('src/RealmPortal.Web'),env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',ASPNETCORE_URLS:base,Backend__Mode:'Http',Backend__BaseUrl:backendUrl},stdio:'ignore',windowsHide:true});
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await page.goto(base+'/login');await page.locator('[name=account]').fill('TESTACCOUNT');await page.locator('[name=password]').fill('stub-password');await page.locator('form[action="/auth/login"] button').click();await page.goto(base+'/wallet');const start=page.getByRole('button',{name:'SHARD hozzáadása',exact:true});await start.click();await expect(page.getByRole('alert')).toContainText('A szolgáltatás jelenleg nem érhető el. Próbáld újra később.');await expect(start).toBeDisabled();await page.screenshot({path:'artifacts/wallet-provider-503.png',fullPage:true});await expect(page.getByLabel('SHARD mennyisége',{exact:true})).toBeDisabled();await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.getByRole('status')).toContainText('A SHARD-jóváírás megtörtént.');await expect(start).toBeEnabled();expect(attempts).toHaveLength(2);expect(attempts[1]).toEqual(attempts[0]);await expect(page.locator('.summary-grid strong').first()).toHaveText('10 SHARD');}
 finally{web.kill();backend.closeAllConnections();await new Promise(r=>backend.close(r));}
});
