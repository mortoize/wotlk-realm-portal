import {test,expect} from '@playwright/test';
import {createServer,request as forward} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {mkdir} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';
const fn=process.env.FUNCTIONS_URL;const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const admin={'X-Portal-Service-Key':key,'X-Demo-Account':'9001','X-Demo-Role':'admin'};
async function fixture(request,run){
 test.skip(!fn,'Set FUNCTIONS_URL.');const o=await(await request.get(fn+'/lifecycle/options?realm=lady',{headers:admin})).json();expect((await request.post(fn+'/admin/lifecycle/policy',{headers:admin,data:{requestId:randomUUID(),policy:{...o.policy,migrationEnabled:true,accountLimit:1}}})).ok()).toBe(true);
 const state={failOptions:true,loseDraft:false,sourceName:'Fault'+randomUUID().replace(/[^a-f]/g,'').slice(0,7)};
 const proxy=createServer((req,res)=>{let body='';req.on('data',x=>body+=x);req.on('end',()=>{
  if(state.failOptions&&req.url.startsWith('/api/v1/lifecycle/options')){res.writeHead(503,{'Content-Type':'application/json'});res.end('{"error":"Injected outage"}');return;}
  const lose=state.loseDraft&&req.method==='POST'&&req.url==='/api/v1/lifecycle/drafts';if(lose)state.loseDraft=false;
  const upstream=forward(new URL(req.url,new URL(fn).origin),{method:req.method,headers:req.headers},reply=>{if(lose){reply.resume();reply.on('end',()=>{res.writeHead(503,{'Content-Type':'application/json'});res.end('{"error":"Injected lost reply after stored draft"}');});}else{res.writeHead(reply.statusCode,reply.headers);reply.pipe(res);}});upstream.on('error',()=>{if(!res.headersSent)res.writeHead(503);res.end();});upstream.end(body);
 });});
 await new Promise(r=>proxy.listen(0,'127.0.0.1',r));const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:`http://127.0.0.1:${proxy.address().port}/api/`},stdio:['ignore','pipe','pipe']});let diagnostics='';for(const stream of [web.stdout,web.stderr])stream.on('data',x=>diagnostics=(diagnostics+x).slice(-6000));
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await run({base,state});}catch(e){console.log(diagnostics);throw e;}finally{const owner={...admin,'X-Demo-Account':'101','X-Demo-Role':'player'};const pending=await request.get(fn+'/lifecycle/requests?realm=lady&status=verification-pending&search='+state.sourceName,{headers:owner});if(pending.ok())for(const row of(await pending.json()).rows)if(row.sourceName===state.sourceName)await request.post(fn+'/lifecycle/actions',{headers:owner,data:{id:row.id,action:'cancel'}});web.kill();proxy.closeAllConnections();await new Promise(r=>proxy.close(r));}
}
test('Migration recovers from outage and a lost reply without creating a second request',async({page,request})=>fixture(request,async({base,state})=>{
 await page.goto(base+'/login');await page.locator('[name=account]').selectOption({label:'TESTACCOUNT'});await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto(base+'/account/migration');
 await expect(page.getByRole('alert')).toContainText('A kérelmek nem tölthetők be');await mkdir('.impeccable/review/lifecycle',{recursive:true});await page.setViewportSize({width:390,height:1000});await page.screenshot({path:'.impeccable/review/lifecycle/player-error-390.png',fullPage:true,animations:'disabled'});
 state.failOptions=false;await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.getByRole('textbox',{name:'Forráskarakter neve'})).toBeVisible();state.loseDraft=true;
 await page.getByRole('textbox',{name:'Forráskarakter neve'}).fill(state.sourceName);await page.getByRole('button',{name:'Forrásadatok lekérése'}).click();await expect(page.getByRole('alert')).toContainText('A válasz nem érkezett meg');await page.screenshot({path:'.impeccable/review/lifecycle/player-lost-reply-390.png',fullPage:true,animations:'disabled'});
 await page.getByRole('button',{name:'Előző kérés ellenőrzése',exact:true}).click();await expect(page.locator('.lifecycle-details')).toContainText(state.sourceName);await expect(page.locator('.lifecycle-grid tbody tr').filter({hasText:state.sourceName})).toHaveCount(1);
 await page.getByRole('button',{name:'Kérelem visszavonása',exact:true}).click();await expect(page.locator('.lifecycle-details')).toContainText('A kérelem visszavonva.');
}));
