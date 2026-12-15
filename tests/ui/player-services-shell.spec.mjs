import {test,expect} from '@playwright/test';
import {createServer} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {mkdir} from 'node:fs/promises';

const fn=process.env.FUNCTIONS_URL||'http://127.0.0.1:17811/api/v1';
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const captures='.impeccable/review/player-services';
async function fixture(request,run){
 const seedResponse=await request.get(fn+'/bootstrap',{headers:{'X-Portal-Service-Key':key,'X-Demo-Account':'101','X-Demo-Role':'player'}});expect(seedResponse.status()).toBe(200);const seed=await seedResponse.json();
 const runtime={...seed.runtime,mode:'native',nativeConnections:true,administrationEnabled:true,registrationEnabled:false,realms:seed.realms,portalTitle:"Mortoize's WotLK Test Server"};
 const state={online:false,proofs:[],quotes:[],commands:[],pendingEmail:'',failEmail:false,failSnapshot:false,noCharacters:false,delayQuote:false,releaseQuote:()=>{},quoteReplies:0};
 const security=()=>({totpEnabled:false,totpRequired:false,enrollmentOnly:false,recoveryCodesRemaining:0,email:'',emailVerified:false,policy:{adminTotpRequired:true,playerTotpRequired:false,emailRequired:false},emailVerificationAvailable:true,pendingEmail:state.pendingEmail,pendingEmailExpiresAt:state.pendingEmail?'2026-12-16T12:00:00Z':null});
 const snapshot=()=>({...seed,admin:undefined,runtime,characters:state.noCharacters?[]:seed.characters.map(c=>({...c,revision:1,online:state.online,pendingServiceFlags:0})).concat({...seed.characters[0],id:'fixture-second',name:'FixtureSecond',revision:1,online:state.online,pendingServiceFlags:0}),orders:[],playerServices:['ff','rename','customize','race','faction','dm','pb','recipes','profession'].map(kind=>({kind,available:!['recipes','profession'].includes(kind),reason:['recipes','profession'].includes(kind)?'Ez a szolgáltatás ezen a szerveren még nem rendelhető.':''}))});
 const backend=createServer(async(req,res)=>{
  let text='';for await(const chunk of req)text+=chunk;const url=new URL(req.url,'http://fixture'),path=url.pathname;res.setHeader('content-type','application/json');const reply=x=>res.end(JSON.stringify(x));
  if(path.endsWith('/runtime'))return reply(runtime);
  if(path.endsWith('/auth/login')||path.endsWith('/auth/demo-login'))return reply({account:seed.account,sessionToken:'isolated-native-shell-fixture'});
  if(path.endsWith('/auth/session'))return reply(seed.account);
  if(path.endsWith('/bootstrap')){if(state.failSnapshot){res.statusCode=503;return reply({error:'Controlled character-state failure.'});}return reply(snapshot());}
  if(path.endsWith('/security'))return reply(security());
  if(path.endsWith('/security/actions')){const body=JSON.parse(text);state.proofs.push(body);if(state.failEmail||body.password!=='FixturePass1!'){res.statusCode=401;return reply({error:'Érvénytelen jelszó vagy ellenőrzőkód.'});}state.pendingEmail=body.email;return reply({message:'Queued.',status:security()});}
  if(path.endsWith('/quotes')){const body=JSON.parse(text);state.quotes.push(body);if(state.delayQuote)await new Promise(r=>state.releaseQuote=r);state.quoteReplies++;return reply({id:'quote-fixture',kind:body.kind,name:'Race Change',realmId:body.realmId,characterId:body.characterId,target:'Testpal',revision:1,price:'7',expiresAt:new Date(Date.now()+300000).toISOString(),details:['A következő belépéskor a karakterválasztón fejezheted be a módosítást.'],request:body});}
  if(path.endsWith('/commands')){state.commands.push(JSON.parse(text));return reply({message:'Native fixture acknowledgement.',snapshot:snapshot()});}
  if(path.includes('/armory')||path.includes('/items/')||path.endsWith('/status')){const route=path.slice(path.indexOf('/v1/')+3)+url.search;const upstream=await request.get(fn+route,{headers:{'X-Portal-Service-Key':key}});res.statusCode=upstream.status();return res.end(await upstream.text());}
  res.statusCode=404;reply({error:'Unexpected isolated fixture route: '+path});
 });
 await new Promise(r=>backend.listen(0,'127.0.0.1',r));const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:`http://127.0.0.1:${backend.address().port}/api/`},stdio:'ignore'});
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await run({base,state});}
 finally{state.releaseQuote();web.kill();backend.closeAllConnections();await new Promise(r=>backend.close(r));}
}
async function login(page,base){await page.goto(base+'/login');await page.locator('[name=account]').fill('TESTACCOUNT');await page.locator('[name=password]').fill('FixturePass1!');await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function navigate(page,path){const link=page.locator(`.sidebar nav a[href="${path}"]`);if(!await link.isVisible())await page.getByRole('button',{name:'Menü',exact:true}).click();await link.click();}
async function fit(page){expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);const footer=await page.locator('.site-footer').boundingBox(),workspace=await page.locator('.workspace').boundingBox();expect(Math.abs(footer.x-workspace.x)).toBeLessThan(2);expect(Math.abs(footer.width-workspace.width)).toBeLessThan(2);for(const link of await page.locator('.site-footer nav a').all())expect((await link.boundingBox()).height).toBeGreaterThanOrEqual(44);}

test('AuthenticatedArmoryStatusAndItemNavigationKeepShellHeaderTemplateAndAlignedFooter',async({page,request})=>fixture(request,async({base})=>{
 const errors=[];page.on('pageerror',e=>errors.push(e.message));await login(page,base);const marker=await page.evaluate(()=>window.__shellMarker=crypto.randomUUID());await mkdir(captures,{recursive:true});
 for(const theme of ['dalaran','icecrown','chronicle']){
  await page.locator('header .header-appearance select').selectOption(theme);
  for(const width of [390,768,1440]){
   await page.setViewportSize({width,height:900});await navigate(page,'/armory');await expect(page.locator('.armory-grid tbody tr').first()).toBeVisible();
   await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);await expect(page.locator('.sidebar')).toBeVisible();await fit(page);
   await page.screenshot({path:`${captures}/shell-armory-${theme}-${width}.png`,fullPage:true,animations:'disabled'});
   await page.locator('.armory-grid tbody a').first().click();await expect(page.locator('.character-sheet')).toBeVisible();await expect(page.locator('.sidebar')).toBeVisible();await fit(page);
   await navigate(page,'/status');await expect(page.locator('main tbody tr')).toHaveCount(2);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);await fit(page);
   await page.screenshot({path:`${captures}/shell-status-${theme}-${width}.png`,fullPage:true,animations:'disabled'});
   expect(await page.evaluate(()=>window.__shellMarker)).toBe(marker);
   await expect(page.locator('.site-footer')).toContainText(`© ${new Date().getUTCFullYear()} Mortoize · RealmPortal`);await expect(page.locator('.site-footer').getByRole('link',{name:'RealmPortal',exact:true})).toHaveAttribute('href','https://github.com/mortoize/wotlk-realm-portal');await expect(page.locator('.demo')).toHaveCount(0);
  }
 }
 await page.goto(base+'/items/A01');await expect(page.locator('.item-tooltip')).toContainText('Stamina');await expect(page.locator('.sidebar')).toBeVisible();await fit(page);
 await page.locator('.brand .server-home').click();await expect(page).toHaveURL(base+'/');expect(errors).toEqual([]);
}));

test('NativeFirstEmailFormQueuesWithOwnProofAndKeepsPendingAddressAfterReload',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/account/security');const panel=page.locator('.account-email');await expect(panel).toContainText('Még nincs e-mail-cím megadva.');await expect(panel.getByLabel('E-mail-cím megadása',{exact:true})).toBeEnabled();
 await panel.getByLabel('E-mail-cím megadása',{exact:true}).fill('first@example.test');await panel.getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('wrong');await panel.getByRole('button',{name:'Mentés és ellenőrző levél kérése'}).click();await expect(panel.getByRole('alert')).toHaveText('Érvénytelen jelszó vagy ellenőrzőkód.');await expect(panel.getByLabel('E-mail-cím megadása',{exact:true})).toHaveValue('first@example.test');
 await panel.getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('FixturePass1!');await panel.getByRole('button',{name:'Mentés és ellenőrző levél kérése'}).click();await expect(panel.getByRole('status')).toContainText('Az ellenőrző levél várólistára került.');expect(state.proofs.at(-1)).toMatchObject({action:5,email:'first@example.test',password:'FixturePass1!',language:'hu'});
 await expect(panel).toContainText('Megerősítésre vár: first@example.test');await page.reload();await expect(panel).toContainText('Megerősítésre vár: first@example.test');await expect(panel).toContainText('Még nincs e-mail-cím megadva.');
 for(const width of [390,1440]){await page.setViewportSize({width,height:900});await fit(page);await page.screenshot({path:`${captures}/first-email-${width}.png`,fullPage:true,animations:'disabled'});}
}));

test('NativeServiceSelectionUsesCurrentOnlineStateAndAccountScopedAccess',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/shop');const kind=page.getByRole('combobox',{name:'Szolgáltatás',exact:true});await kind.selectOption('race');const quote=page.getByRole('button',{name:'Tételes ajánlat kérése',exact:true});await expect(quote).toBeEnabled();
 state.online=true;await expect(quote).toBeDisabled({timeout:10000});await expect(page.locator('main')).toContainText('Ehhez a művelethez lépj ki a karakterrel a játékból.');expect(state.quotes).toEqual([]);
 state.online=false;await expect(quote).toBeEnabled({timeout:10000});await quote.click();await expect(page.locator('#quote-panel')).toContainText('7 SHARD');expect(state.quotes.at(-1)).toMatchObject({kind:'race',characterId:expect.any(String)});
 await kind.selectOption('faction');await expect(page.locator('#quote-panel')).toHaveCount(0);await quote.click();expect(state.quotes.at(-1).kind).toBe('faction');
 await kind.selectOption('dm');await quote.click();expect(state.quotes.at(-1)).toMatchObject({kind:'dm',characterId:null});
 await kind.selectOption('recipes');await expect(page.locator('main')).toContainText('Ez a szolgáltatás ezen a szerveren még nem rendelhető.');await expect(quote).toBeDisabled();expect(state.commands).toEqual([]);
 await kind.selectOption('ff');await expect(page.getByRole('combobox',{name:'FastForward mód'})).toBeEnabled();for(const width of [1440,390]){await page.setViewportSize({width,height:900});await fit(page);await page.screenshot({path:`${captures}/native-services-${width}.png`,fullPage:true,animations:'disabled'});}
}));

for(const changed of ['service','character','realm'])test(`LateNativeQuoteCannotReturnAfterChanging${changed}`,async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/shop');const kind=page.getByRole('combobox',{name:'Szolgáltatás',exact:true});await kind.selectOption('race');const submit=page.getByRole('button',{name:'Tételes ajánlat kérése',exact:true});await expect(submit).toBeEnabled();state.delayQuote=true;await submit.click();await expect.poll(()=>state.quotes.length).toBe(1);
 if(changed==='service')await kind.selectOption('customize');
 if(changed==='character')await page.getByRole('combobox',{name:'Célkarakter',exact:true}).selectOption('fixture-second');
 if(changed==='realm')await page.locator('header').getByRole('combobox',{name:'Realm',exact:true}).selectOption('test');
 state.releaseQuote();await expect.poll(()=>state.quoteReplies).toBe(1);await expect(page.locator('header .header-appearance button')).toBeEnabled();await expect(page.locator('#quote-panel')).toHaveCount(0);expect(state.commands).toEqual([]);
}));

test('NativeCharacterStateFailureBlocksPurchaseAndExplicitRetryRecovers',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/shop');await page.getByRole('combobox',{name:'Szolgáltatás',exact:true}).selectOption('race');const submit=page.getByRole('button',{name:'Tételes ajánlat kérése',exact:true});await expect(submit).toBeEnabled();state.failSnapshot=true;
 await expect(page.getByRole('alert')).toHaveText('A karakter állapota nem ellenőrizhető. Próbáld újra.',{timeout:10000});await expect(submit).toBeDisabled();await expect(page.getByText('A karakter állapotának ellenőrzése…',{exact:true})).toHaveCount(0);await page.screenshot({path:`${captures}/services-state-failure.png`,fullPage:true,animations:'disabled'});
 state.failSnapshot=false;await page.getByRole('button',{name:'Karakterállapot újraellenőrzése',exact:true}).click();await expect(submit).toBeEnabled();await expect(page.getByRole('alert')).toHaveCount(0);expect(state.quotes).toEqual([]);await page.screenshot({path:`${captures}/services-state-recovered.png`,fullPage:true,animations:'disabled'});
}));

test('NativeEmptyUnavailableStatesAndEnglishQuoteUsePlayerFacingLocalizedCopy',async({page,request})=>fixture(request,async({base,state})=>{
 state.noCharacters=true;await login(page,base);await navigate(page,'/shop');await expect(page.locator('main')).toContainText('Ezen a realmen nincs karaktered. Új karakterhez a Prepare módot választhatod.');await expect(page.locator('main')).not.toContainText('mintakarakter');await expect(page.getByRole('combobox',{name:'FastForward mód'})).toHaveValue('prepare');
 await page.getByRole('combobox',{name:'Szolgáltatás',exact:true}).selectOption('recipes');await expect(page.locator('main')).toContainText('Ez a szolgáltatás ezen a szerveren még nem rendelhető.');await page.setViewportSize({width:390,height:900});await page.screenshot({path:`${captures}/services-empty-unavailable-390.png`,fullPage:true,animations:'disabled'});
 state.noCharacters=false;await page.locator('.language-picker select').selectOption('en');await page.locator('.language-picker button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto(base+'/shop');const kind=page.getByRole('combobox',{name:'Service',exact:true});await kind.selectOption('race');await expect(page.locator('.service-selection button.primary')).toBeEnabled();await page.locator('.service-selection button.primary').click();await expect(page.locator('#quote-panel h2')).toHaveText('Quote: Race Change');await expect(page.locator('#quote-panel')).not.toContainText('ajánlat');
 await page.setViewportSize({width:1440,height:900});await fit(page);await page.screenshot({path:`${captures}/services-english-quote-1440.png`,fullPage:true,animations:'disabled'});
}));
