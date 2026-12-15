import {test,expect} from '@playwright/test';
import {createServer} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';

test('MailSendFeedbackTracksOwnReceiptProcessingOutcomesAndRequestFailures',async({page,request})=>{
 const api=process.env.FUNCTIONS_URL||'http://127.0.0.1:17841/api/v1';const headers={'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'9001','X-Demo-Role':'admin'};
 const seed=await(await request.get(api+'/bootstrap',{headers})).json();const actor={...seed.account,isAdmin:true};
 const runtime={mode:'native',nativeConnections:true,administrationEnabled:true,registrationEnabled:false,realms:seed.realms,portalTitle:'Mail feedback test'};
 const settings={provider:'dummy',authentication:'password',publicBaseUrl:'http://localhost',revision:1,policy:{adminTotpRequired:true},templates:[]};
 const state={id:'',status:'queued',posts:0,reads:0,reject:false,failPolling:false};
 const row=(id,status)=>({id,kind:'test',recipient:'t***@example.test',status,attempts:1,createdAt:new Date().toISOString(),error:'',synthetic:status==='synthetic'});
 const server=createServer(async(req,res)=>{
  for await(const _ of req){}const path=req.url.split('?')[0];res.setHeader('content-type','application/json');const reply=x=>res.end(JSON.stringify(x));
  if(path.endsWith('/runtime'))return reply(runtime);
  if(path.endsWith('/status'))return reply({service:'RealmPortal.Functions',mode:'native',nativeConnections:true,realms:seed.realms,checkedAt:new Date().toISOString()});
  if(path.endsWith('/auth/login')||path.endsWith('/auth/demo-login'))return reply({account:actor,sessionToken:'mail-feedback-owned-session'});
  if(path.endsWith('/auth/session'))return reply(actor);
  if(path.endsWith('/bootstrap'))return reply({...seed,account:actor,runtime});
  if(path.endsWith('/profile'))return reply({displayName:'',bio:'',language:'hu',avatar:'',revision:0});
  if(path.endsWith('/security/mail/actions')){state.posts++;if(state.reject){res.statusCode=409;return reply({error:'Válassz levélküldőt.'});}state.id='receipt-'+state.posts;state.status='queued';return reply({message:'Queued',messageId:state.id});}
  if(path.endsWith('/security/mail')){state.reads++;if(state.id&&state.failPolling){res.statusCode=503;return reply({error:'Unavailable'});}return reply({settings,messages:[row('unrelated-newest','accepted'),...(state.id?[row(state.id,state.status)]:[])]});}
  res.statusCode=404;reply({error:'Unexpected fixture path'});
 });await new Promise(r=>server.listen(0,'127.0.0.1',r));
 const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:`http://127.0.0.1:${server.address().port}/api/`},stdio:'ignore'});
 try{
  await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);
  await page.goto(base+'/admin/login');await page.locator('[name=account]').fill('SERVERADMIN');await page.locator('[name=password]').fill('fixture-password');await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto(base+'/admin/mail');
  await page.getByLabel('Tesztlevél címzettje',{exact:true}).fill('test@example.test');const feedback=page.locator('.mail-test-feedback');
  const outcomes=[['accepted','A szolgáltató átvette a tesztlevelet.'],['synthetic','A Dummy tesztlevél elkészült.'],['failed','A tesztlevél küldése nem sikerült.'],['unknown','A küldés eredménye bizonytalan.'],['expired','A tesztlevél küldése nem sikerült.'],['retry','Átmeneti küldési hiba történt.']];
  for(const [status,message]of outcomes){
   await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();await expect(feedback).toContainText('A tesztlevél várólistára került.');await expect(page.getByRole('button',{name:'Tesztlevél feldolgozása…',exact:true})).toBeDisabled();
   const posts=state.posts;await page.getByRole('button',{name:'Tesztlevél feldolgozása…',exact:true}).evaluate(button=>button.click());expect(state.posts).toBe(posts);
   state.status='processing';await expect(feedback).toContainText('Küldés alatt');state.status=status;await expect(feedback).toContainText(message);await expect(page.getByRole('button',{name:'Tesztlevél küldése',exact:true})).toBeEnabled();
  }
  state.reject=true;await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();await expect(feedback.getByRole('alert')).toHaveText('Válassz levélküldőt.');await expect(page.getByRole('button',{name:'Tesztlevél küldése',exact:true})).toBeEnabled();
  state.reject=false;state.failPolling=true;await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();await expect(feedback.getByRole('alert')).toHaveText('Az állapot frissítése nem sikerült. Ellenőrizd a küldési naplót.');
  state.failPolling=false;await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();await expect(feedback).toContainText('A tesztlevél várólistára került.');await page.goto(base+'/admin');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page).toHaveURL(base+'/admin');await expect(feedback).toHaveCount(0);
 }finally{web.kill();server.closeAllConnections();await new Promise(r=>server.close(r));}
});
