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
 const state={online:false,proofs:[],quotes:[],commands:[],pendingEmail:'',failEmail:false,failSnapshot:false,noCharacters:false,delayQuote:false,releaseQuote:()=>{},quoteReplies:0,owned:[],catalogFail:false,reservations:[],reservationRequests:[],emptyStats:false,reservationNext:null,reservationFail:false};
 const security=()=>({totpEnabled:false,totpRequired:false,enrollmentOnly:false,recoveryCodesRemaining:0,email:'',emailVerified:false,policy:{adminTotpRequired:true,playerTotpRequired:false,emailRequired:false},emailVerificationAvailable:true,pendingEmail:state.pendingEmail,pendingEmailExpiresAt:state.pendingEmail?'2026-12-16T12:00:00Z':null});
 const snapshot=()=>({...seed,admin:undefined,runtime,characters:state.noCharacters?[]:seed.characters.map(c=>({...c,revision:1,online:state.online,pendingServiceFlags:0})).concat({...seed.characters[0],id:'fixture-second',name:'FixtureSecond',revision:1,online:state.online,pendingServiceFlags:0}),orders:[],playerServices:['ff','rename','customize','race','faction','dm','pb','recipes','profession'].map(kind=>({kind,available:!['recipes','profession'].includes(kind),reason:['recipes','profession'].includes(kind)?'Ez a szolgáltatás ezen a szerveren még nem rendelhető.':''}))});
 const backend=createServer(async(req,res)=>{
  let text='';for await(const chunk of req)text+=chunk;const url=new URL(req.url,'http://fixture'),path=url.pathname;res.setHeader('content-type','application/json');const reply=x=>res.end(JSON.stringify(x));
  if(path.endsWith('/runtime'))return reply(runtime);
  if(path.endsWith('/auth/login')||path.endsWith('/auth/demo-login'))return reply({account:seed.account,sessionToken:'isolated-native-shell-fixture'});
  if(path.endsWith('/auth/session'))return reply(seed.account);
  if(path.endsWith('/bootstrap')){if(state.failSnapshot){res.statusCode=503;return reply({error:'Controlled character-state failure.'});}return reply(snapshot());}
  if(path.endsWith('/services')){if(state.catalogFail){res.statusCode=503;return reply({error:'Controlled catalog failure.'});}return reply({realmId:url.searchParams.get('realm'),services:snapshot().playerServices.filter(s=>!state.owned.includes(s.kind))});}
  if(path.endsWith('/services/reservations')){if(state.reservationFail){res.statusCode=503;return reply({error:'Controlled FF read failure.'});}state.reservationRequests.push(Object.fromEntries(url.searchParams));return reply({realmId:url.searchParams.get('realm'),jobs:state.reservations,hasMore:!!state.reservationNext,nextBefore:state.reservationNext});}
  if(path.endsWith('/security'))return reply(security());
  if(path.endsWith('/security/actions')){const body=JSON.parse(text);state.proofs.push(body);if(state.failEmail||body.password!=='FixturePass1!'){res.statusCode=401;return reply({error:'Érvénytelen jelszó vagy ellenőrzőkód.'});}state.pendingEmail=body.email;return reply({message:'Queued.',status:security()});}
  if(path.endsWith('/quotes')){const body=JSON.parse(text);state.quotes.push(body);if(state.delayQuote&&body.kind==='race')await new Promise(r=>state.releaseQuote=r);state.quoteReplies++;return reply({id:'quote-'+state.quoteReplies,kind:body.kind,name:({race:'Race Change',faction:'Faction Change',customize:'Kinézet megváltoztatása',ff:'Karakter LVLUP · FastForward',dm:'Dungeon Master hozzáférés'})[body.kind]||body.kind,realmId:body.realmId,characterId:body.characterId,target:'Testpal',revision:1,price:'7',expiresAt:new Date(Date.now()+300000).toISOString(),details:['A következő belépéskor a karakterválasztón fejezheted be a módosítást.'],request:body});}
  if(path.endsWith('/commands')){state.commands.push(JSON.parse(text));return reply({message:'Native fixture acknowledgement.',snapshot:snapshot()});}
  if(path.includes('/armory')||path.includes('/items/')||path.endsWith('/status')){const route=path.slice(path.indexOf('/v1/')+3)+url.search;const upstream=await request.get(fn+route,{headers:{'X-Portal-Service-Key':key}});res.statusCode=upstream.status();if(state.emptyStats&&path.includes('/armory/')&&upstream.status()===200){const body=await upstream.json();body.stats=[];return reply(body);}return res.end(await upstream.text());}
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


test('NativeServicesAutomaticallyPriceSelectionHideOwnedAccessAndBlockOnlinePurchase',async({page,request})=>fixture(request,async({base,state})=>{
 state.owned=['dm'];await login(page,base);await navigate(page,'/shop');const kind=page.getByRole('combobox',{name:'Szolgáltatás',exact:true});await expect(kind.locator('option[value=dm]')).toHaveCount(0);await expect(page.getByRole('button',{name:'Tételes ajánlat kérése',exact:true})).toHaveCount(0);
 await kind.selectOption('race');await expect(page.locator('#quote-panel h2')).toHaveText('Race Change');await expect(page.getByRole('button',{name:'Megerősítés · 7 SHARD',exact:true})).toBeEnabled();expect(state.commands).toEqual([]);
 state.online=true;await expect(page.locator('#quote-panel')).toHaveCount(0,{timeout:10000});await expect(page.locator('main')).toContainText('Ehhez a művelethez lépj ki a karakterrel a játékból.');expect(state.commands).toEqual([]);
 state.online=false;await expect(page.locator('#quote-panel h2')).toHaveText('Race Change',{timeout:10000});await kind.selectOption('faction');await expect(page.locator('#quote-panel h2')).toHaveText('Faction Change');expect(state.quotes.at(-1)).toMatchObject({kind:'faction',characterId:expect.any(String)});
 await kind.selectOption('pb');await expect.poll(()=>state.quotes.at(-1)?.kind).toBe('pb');expect(state.quotes.at(-1).characterId).toBeNull();
 await kind.selectOption('recipes');await expect(page.locator('main')).toContainText('Ez a szolgáltatás ezen a szerveren még nem rendelhető.');await expect(page.locator('#quote-panel')).toHaveCount(0);expect(state.commands).toEqual([]);
 state.reservations=[{jobId:'73',status:'reserved',classId:5,level:80,gear:'pre-raid',spec:'Discipline',characterName:'',createdAt:'2026-12-14T10:00:00Z'}];await kind.selectOption('ff');await expect(page.locator('#quote-panel')).toBeVisible();await expect(page.locator('.ff-reservations')).toContainText('#73');for(const width of [1440,390]){await page.setViewportSize({width,height:1000});await fit(page);await page.screenshot({path:`.impeccable/review/service-flow/services-${width}.png`,fullPage:true,animations:'disabled'});}
}));

for(const changed of ['service','character','realm'])test(`AutomaticPriceIgnoresLateReplyAfterChanging${changed}`,async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/shop');await expect(page.locator('#quote-panel')).toBeVisible();state.delayQuote=true;const kind=page.getByRole('combobox',{name:'Szolgáltatás',exact:true});await kind.selectOption('race');await expect.poll(()=>state.quotes.at(-1)?.kind).toBe('race');
 state.delayQuote=false;
 if(changed==='service')await kind.selectOption('customize');
 if(changed==='character')await page.getByRole('combobox',{name:'Célkarakter',exact:true}).selectOption('fixture-second');
 if(changed==='realm')await page.locator('header').getByRole('combobox',{name:'Realm',exact:true}).selectOption('test');
 await expect.poll(()=>state.quotes.at(-1)?.[changed==='service'?'kind':changed==='character'?'characterId':'realmId']).toBe(changed==='service'?'customize':changed==='character'?'fixture-second':'test');
 await expect(page.locator('#quote-panel')).toBeVisible();const expectedQuote='quote-'+state.quoteReplies;state.releaseQuote();await expect(page.locator('#quote-panel')).toBeVisible();await page.getByRole('button',{name:/^Megerősítés ·/}).click();await expect(page).toHaveURL(/\/orders$/);expect(state.commands).toHaveLength(1);const quote=state.commands[0].quoteId;expect(quote).toBe(expectedQuote);expect(state.commands[0].quoteId).not.toBe('quote-1');
}));

test('NativeStateFailureRemovesPriceAndRecoversWithoutAQuoteButton',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base);await navigate(page,'/shop');await page.getByRole('combobox',{name:'Szolgáltatás',exact:true}).selectOption('race');await expect(page.locator('#quote-panel')).toBeVisible();state.failSnapshot=true;
 await expect(page.locator('main')).toContainText('A karakter állapota nem ellenőrizhető. Próbáld újra.',{timeout:10000});await expect(page.locator('#quote-panel')).toHaveCount(0);expect(state.commands).toEqual([]);
 state.failSnapshot=false;await expect(page.locator('#quote-panel h2')).toHaveText('Race Change',{timeout:10000});
}));

test('ExistingNativeFastForwardReservationsAppearWithoutPortalOrdersAndHandleEmptyRealm',async({page,request})=>fixture(request,async({base,state})=>{
 state.reservations=[{jobId:'73',status:'reserved',classId:5,level:80,gear:'pre-raid',spec:'Discipline',characterName:'',createdAt:'2026-12-14T10:00:00Z'}];await login(page,base);await navigate(page,'/shop');await expect(page.locator('.ff-reservations')).toContainText('Priest · Discipline');await expect(page.locator('.ff-reservations')).toContainText('#73');expect(state.reservationRequests[0]).toMatchObject({realm:'lady',before:''});expect(state.commands).toEqual([]);
 state.reservations=[];await page.locator('.ff-reservations').getByRole('button',{name:'Frissítés',exact:true}).click();await expect(page.locator('.ff-reservations')).toContainText('Nincs új karakterre kért FastForward ezen a realmen.');
}));

test('HeaderLanguageAppliesImmediatelyOnCurrentRouteAndLogoutAlignsWithFields',async({page,request})=>fixture(request,async({base})=>{
 await login(page,base);await navigate(page,'/shop');await page.locator('.language-picker select').selectOption('en');await expect(page.locator('html')).toHaveAttribute('lang','en');await expect(page).toHaveURL(base+'/shop');await expect(page.locator('.language-picker button')).toHaveCount(0);await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.reload();await expect(page.locator('html')).toHaveAttribute('lang','en');
 for(const theme of ['dalaran','icecrown','chronicle']){await page.locator('.header-appearance select').selectOption(theme);await page.setViewportSize({width:1440,height:1000});const logout=await page.locator('form[action="/auth/logout"] button').boundingBox(),language=await page.locator('.language-picker select').boundingBox();expect(Math.abs(logout.y+logout.height-language.y-language.height)).toBeLessThan(2);await fit(page);}
 await page.setViewportSize({width:390,height:900});await fit(page);await page.screenshot({path:'.impeccable/review/service-flow/header-mobile.png',fullPage:true,animations:'disabled'});
}));

test('NativeCharacterWithoutSavedStatsExplainsLoginLogoutInsteadOfInventingValues',async({page,request})=>fixture(request,async({base,state})=>{
 state.emptyStats=true;await page.goto(base+'/armory/lady/p1');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.locator('.character-sheet')).toBeVisible();await page.getByRole('button',{name:'Stats',exact:true}).click();await expect(page.locator('.stats-empty')).toContainText('Még nincs mentett statlap');await expect(page.locator('.stats-empty')).toContainText('Lépj be a karakterrel a játékba, majd lépj ki.');await expect(page.locator('.character-stat-rows')).toHaveCount(0);await page.screenshot({path:'.impeccable/review/service-flow/stats-empty.png',fullPage:true,animations:'disabled'});
}));

test('NativeReservationPaginationUsesCursorAndFailureHidesStaleJobs',async({page,request})=>fixture(request,async({base,state})=>{
 const row=id=>({jobId:id,status:'reserved',classId:6,level:80,gear:'heroic',spec:'Frost',characterName:'',createdAt:'2026-12-14T10:00:00Z'});state.reservations=[row('73')];state.reservationNext='73';await login(page,base);await navigate(page,'/shop');await expect(page.locator('.ff-reservations')).toContainText('Death Knight · Frost');state.reservations=[row('70')];state.reservationNext=null;await page.getByRole('button',{name:'Régebbi foglalások',exact:true}).click();await expect(page.locator('.ff-reservations')).toContainText('#70');expect(state.reservationRequests.at(-1)).toMatchObject({realm:'lady',before:'73'});await expect(page.locator('.ff-reservations')).not.toContainText('#73');
 state.reservationFail=true;await page.locator('.ff-reservations').getByRole('button',{name:'Frissítés',exact:true}).click();await expect(page.locator('.ff-reservations [role=alert]')).toBeVisible();await expect(page.locator('.reservation-list')).toHaveCount(0);state.reservationFail=false;await page.locator('.ff-reservations').getByRole('button',{name:'Frissítés',exact:true}).click();await expect(page.locator('.ff-reservations')).toContainText('#70');
}));

test('NativeCatalogFailureHasNoPriceUntilExplicitRetrySucceeds',async({page,request})=>fixture(request,async({base,state})=>{
 state.catalogFail=true;await login(page,base);await navigate(page,'/shop');await expect(page.locator('main [role=alert]')).toHaveText('A szolgáltatások most nem tölthetők be.');await expect(page.locator('#quote-panel')).toHaveCount(0);expect(state.quotes).toEqual([]);state.catalogFail=false;await page.locator('main').getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.locator('#quote-panel')).toBeVisible();
}));
