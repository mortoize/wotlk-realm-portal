import {test,expect} from '@playwright/test';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {randomBytes} from 'node:crypto';
const bridge=fileURLToPath(new URL('./control.py',import.meta.url)).replaceAll('\\','/').replace(/^([A-Za-z]):/,(_,d)=>'/mnt/'+d.toLowerCase());
const control=data=>JSON.parse(execFileSync('wsl.exe',['-e','python3',bridge],{input:JSON.stringify(data),encoding:'utf8',timeout:90000,windowsHide:true}));
const name='RP'+randomBytes(6).toString('hex').toUpperCase(),password='P!'+randomBytes(6).toString('hex');
const call=(method,path,data,token)=>control({action:'api',method,path,data,headers:{'X-Portal-Service-Key':'operator-internal-key',...(token?{Authorization:'Bearer '+token}:{})}});
const access=()=>{const r=call('POST','/auth/login',{account:name,password,area:'admin',code:''});expect(r.status).toBe(200);return r.body.sessionToken;};
const bootstrap=token=>{const r=call('GET','/bootstrap',undefined,token);expect(r.status).toBe(200);return r.body;};
const command=(token,data)=>call('POST','/commands',{requestId:crypto.randomUUID(),realmId:'1',...data},token);
let character,original;
async function login(page){await page.goto('/admin/login');await page.locator('[name=account]').fill(name);await page.locator('[name=password]').fill(password);await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
function quote(token,action,extra={}){return call('POST','/quotes',{kind:'admin-character',realmId:'1',characterId:character.guid,adminAction:{action,level:80,reason:'Portal admin regression fixture',...extra.actionOptions},...extra.request},token);}

test.beforeAll(()=>{
 expect(call('POST','/auth/register',{account:name,password,confirmPassword:password}).status).toBe(201);control({action:'track',name});control({action:'gm',name,realm:-1});
 original=bootstrap(access()).admin.settings;character=control({action:'clone',name});
});
test.afterAll(()=>{
 control({action:'gm',name,realm:-1});const token=access(),settings=bootstrap(token).admin.settings;
 expect(command(token,{operation:'SaveSettings',settings:{...original,revision:settings.revision},reason:'Restore configuration after regression tests'}).status).toBe(200);
 expect(control({action:'cleanup'}).remaining).toBe(0);
});
test.beforeEach(()=>control({action:'gm',name,realm:-1}));

test('NativeAdminSettingsPersistWithRevisionConflictsAndPrivateCredentials',()=>{
 const token=access(),settings=bootstrap(token).admin.settings;
 expect(settings.realms.find(r=>r.id==='1')).toMatchObject({username:'PORTALSOAP',hasCredentials:true});
 expect(JSON.stringify(settings)).not.toMatch(/SoapPassword|secretsKey|connectionString|"password"/i);
 const changed={...settings,realms:settings.realms.map(r=>r.id==='3'?{...r,username:'ABCDEFGHIJKLMNOPQ'}:r),prices:{...settings.prices,ff:'12345678901234567890'},automaticRewards:true};
 expect(command(token,{operation:'SaveSettings',settings:changed,reason:'Portal test pricing'}).status).toBe(200);
 const saved=bootstrap(token).admin.settings;expect(saved.prices.ff).toBe('12345678901234567890');expect(saved.automaticRewards).toBe(true);expect(saved.revision).toBe(settings.revision+1);
 expect(command(token,{operation:'SaveSettings',settings:changed}).status).toBe(409);
 for(const bad of [{...saved,realms:saved.realms.map(r=>({...r,username:'ABCDEFGHIJKLMNOPQR'}))},{...saved,prices:{...saved.prices,ff:'-1'}},{...saved,providers:saved.providers.map(p=>p.id==='paypal'?{...p,enabled:true}:p)},{...saved,realms:saved.realms.map(r=>({...r,soapHost:'169.254.169.254'}))}])expect(command(token,{operation:'SaveSettings',settings:bad}).status).toBe(400);
 expect(bootstrap(token).admin.settings).toEqual(saved);
});

test('NativeAdditionalPoliciesAndEncryptedProviderCredentialsPersistPrivately',()=>{
 const token=access(),initial=bootstrap(token).admin.settings;const provider=initial.providers.find(p=>p.id!=='dummy'&&!p.hasCredentials);expect(provider).toBeTruthy();
 const secret='portal-integration-only-secret';
 try{
  const changed={...initial,policies:{...initial.policies,rewardTimeZone:'Europe/Budapest',rewardResetHour:4,unstuckCooldownMinutes:45,storePets:false,tradeGold:false,professionTargetSkill:375,includeDiscoveryRecipes:false},providers:initial.providers.map(p=>p.id===provider.id?{...p,environment:'sandbox',clientId:'integration-merchant'}:p)};
  const result=command(token,{operation:'SaveSettings',settings:changed,providerCredentials:[{providerId:provider.id,secret}],reason:'Portal policy regression fixture'});expect(result.status).toBe(200);expect(JSON.stringify(result.body)).not.toContain(secret);
  const saved=bootstrap(token).admin.settings;expect(saved.policies).toMatchObject(changed.policies);expect(saved.providers.find(p=>p.id===provider.id)).toMatchObject({clientId:'integration-merchant',hasCredentials:true});
  expect(command(token,{operation:'SaveSettings',settings:{...saved,policies:{...saved.policies,rewardTimeZone:'invalid/timezone'}}}).status).toBe(400);
  expect(command(token,{operation:'SaveSettings',settings:{...saved,policies:{...saved.policies,professionTargetSkill:451}}}).status).toBe(400);
  control({action:'gm',name,realm:1});const scoped=bootstrap(access()).admin.settings;expect(scoped.providers.every(p=>p.clientId===''&&!p.hasCredentials)).toBe(true);control({action:'gm',name,realm:-1});
 }finally{
  control({action:'gm',name,realm:-1});const current=bootstrap(access()).admin.settings;expect(command(access(),{operation:'SaveSettings',settings:{...initial,revision:current.revision},providerCredentials:[{providerId:provider.id,clear:true}],reason:'Restore policy regression fixture'}).status).toBe(200);
 }
});

test('NativeRealmGmCannotEditGlobalSettingsOrActOutsideItsRealm',()=>{
 control({action:'gm',name,realm:1});const token=access(),snapshot=bootstrap(token);expect(snapshot.admin.canManageSettings).toBe(false);expect(snapshot.admin.settings.realms.map(r=>r.id)).toEqual(['1']);expect(call('GET','/characters?realm=1&q=4',undefined,token).body[0].id).toBe('4');
 expect(command(token,{operation:'SaveSettings',settings:snapshot.admin.settings}).status).toBe(403);
 for(const action of ['kick','revive'])expect(quote(token,action).status).toBe(409);
 expect(call('POST','/quotes',{kind:'admin-character',realmId:'2',characterId:character.guid,adminAction:{action:'rename',reason:'Cross-realm rejection'}},token).status).toBe(403);
 control({action:'gm',name,realm:1,enabled:false});expect(command(token,{operation:'CharacterAction'}).status).toBe(401);
});

test('NativeSoapProbeUsesSavedRealmConnection',()=>{
 const token=access(),settings=bootstrap(token).admin.settings;
 const result=call('POST','/realms/check',{realms:settings.realms.filter(r=>r.id==='1')},token);expect(result.status).toBe(200);expect(result.body).toMatchObject({nativeConnections:true,realms:[{id:'1',online:true}]});
});

test('NativeLevelAndUnstuckChangeOnlyTheSelectedDisposableCharacter',async()=>{
 const token=access();const level=quote(token,'level',{actionOptions:{level:60}});expect(level.status).toBe(200);
 expect(command(token,{operation:'CharacterAction',quoteId:level.body.id}).status).toBe(200);await expect.poll(()=>control({action:'charfacts',name,guid:character.guid}).level,{timeout:15000}).toBe('60');
 const unstuck=quote(token,'unstuck');expect(unstuck.status).toBe(200);const result=command(token,{operation:'CharacterAction',quoteId:unstuck.body.id});expect(result.status).toBe(200);
 const home=control({action:'charfacts',name,guid:character.guid}).homebind[0];await expect.poll(()=>control({action:'charfacts',name,guid:character.guid}).map,{timeout:15000}).toBe(home.mapId);for(const [a,b] of [['position_x','posX'],['position_y','posY'],['position_z','posZ']])await expect.poll(()=>Number(control({action:'charfacts',name,guid:character.guid})[a]),{timeout:15000}).toBeCloseTo(Number(home[b]),2);
});

test('NativeUnstuckWithoutHomebindUsesTheStartingCapital',async()=>{
 const token=access(),destination=control({action:'removehome',name,guid:character.guid});
 const preview=quote(token,'unstuck');expect(preview.status).toBe(200);expect(preview.body.details).toContain('Stormwind');
 const result=command(token,{operation:'CharacterAction',quoteId:preview.body.id});expect(result.status).toBe(200);
 await expect.poll(()=>control({action:'charfacts',name,guid:character.guid}).map,{timeout:15000}).toBe(destination.map);for(const field of ['position_x','position_y','position_z'])await expect.poll(()=>Number(control({action:'charfacts',name,guid:character.guid})[field]),{timeout:15000}).toBeCloseTo(Number(destination[field]),2);
});

test('NativeFastForwardPreviewApplyAndPrepareReturnTrackableNativeJobs',async()=>{
 const token=access();const setup=quote(token,'level',{actionOptions:{level:60}});expect(setup.status).toBe(200);expect(command(token,{operation:'CharacterAction',quoteId:setup.body.id}).status).toBe(200);await expect.poll(()=>control({action:'charfacts',name,guid:character.guid}).level,{timeout:15000}).toBe('60');const profile={mode:'apply',classKey:'death-knight',level:70,gear:'normal',spec:'Frost'};
 const preview=quote(token,'ff',{request:{fastForward:profile}});expect(preview.status).toBe(200);expect(preview.body.details.some(s=>s.includes('Frost'))).toBe(true);
 const result=command(token,{operation:'CharacterAction',quoteId:preview.body.id});expect(result.status).toBe(200);
 let operation=result.body.snapshot.admin.operations[0];expect(operation.nativeJobId).toMatch(/^portal-[A-F0-9]{40}$/);expect(['queued','applying','relocating','completed']).toContain(operation.status);
 const check=command(token,{operation:'ResolveOrder',value:operation.requestId});expect(check.status).toBe(200);expect(check.body.snapshot.admin.operations.find(o=>o.requestId===operation.requestId).status).not.toBe('unknown');
 const reservation=quote(token,'ff',{actionOptions:{targetAccount:name},request:{characterId:null,fastForward:{...profile,mode:'prepare',classKey:'priest',spec:'Holy',level:80,gear:'pre-raid'}}});expect(reservation.status).toBe(200);
 const reserved=command(token,{operation:'CharacterAction',quoteId:reservation.body.id});expect(reserved.status).toBe(200);expect(reserved.body.snapshot.admin.operations[0].status).toBe('reserved');
});

test('NativeCharacterFlagsUseFrozenPreviewAndIdempotentReceipts',async()=>{
 const token=access();expect(quote(token,'rename',{actionOptions:{reason:''}}).status).toBe(400);
 const before=control({action:'charfacts',name,guid:character.guid});expect(Number(before.at_login)&8).toBe(0);const stale=quote(token,'rename');expect(stale.status).toBe(200);const preview=quote(token,'customize');expect(preview.status).toBe(200);expect(preview.body.target).toBe(character.name);
 const request={requestId:crypto.randomUUID(),operation:'CharacterAction',quoteId:preview.body.id,realmId:'1',value:'kick',characterId:'4',reason:'Forged target must be ignored'};
 const result=call('POST','/commands',request,token);expect(result.status).toBe(200);
 await expect.poll(()=>Number(control({action:'charfacts',name,guid:character.guid}).at_login)&8,{timeout:15000}).toBe(8);
 expect(command(token,{operation:'CharacterAction',quoteId:stale.body.id}).status).toBe(409);
 for(const [action,flag] of [['rename',1],['race',128],['faction',64]]){const next=quote(token,action);expect(next.status).toBe(200);expect(command(token,{operation:'CharacterAction',quoteId:next.body.id}).status).toBe(200);await expect.poll(()=>Number(control({action:'charfacts',name,guid:character.guid}).at_login)&flag,{timeout:15000}).toBe(flag);}
 expect(call('POST','/commands',request,token).status).toBe(200);expect(call('POST','/commands',{...request,requestId:crypto.randomUUID()},token).status).toBe(409);expect(call('POST','/commands',{...request,value:'level'},token).status).toBe(409);
 const operations=bootstrap(token).admin.operations.filter(o=>o.requestId.endsWith(':'+request.requestId));expect(operations).toHaveLength(1);expect(operations[0]).toMatchObject({characterId:character.guid,status:'accepted',reason:'Portal admin regression fixture'});
});

test('NativeArmoryBotClassificationCoversListRankSearchAndDirectDetail',()=>{
 const token=access();control({action:'bot',name});
 try{
  for(const path of ['/armory?realm=1&search='+character.name,'/armory?realm=1&sort=ilvl&descending=true&search='+character.name]){const r=call('GET',path);expect(r.status).toBe(200);expect(r.body.total).toBe(0);expect(r.body.rows).toEqual([]);}
  expect(call('GET','/armory/1/'+character.guid).status).toBe(404);
  const found=call('GET','/characters?realm=1&q='+character.guid,undefined,token);expect(found.body.find(c=>c.id===character.guid).isBot).toBe(true);
 }finally{control({action:'bot',name,enabled:false});}
 expect(call('GET','/armory/1/'+character.guid).status).toBe(200);
});

test('NativeAdminUiOffersScopedSettingsPreviewAndOperationHistory',async({page})=>{
 await page.setViewportSize({width:1440,height:1000});await login(page);await page.goto('/admin/characters');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const search=page.getByRole('combobox',{name:/Karakter keresése/});await search.fill(character.name);await page.getByRole('option').filter({hasText:character.name}).click();
 await page.getByLabel('Adminisztrátori indok').fill('UI preview only; no native change');await page.getByRole('button',{name:'Művelet ellenőrzése',exact:true}).click();await expect(page.getByRole('button',{name:'Művelet végrehajtása',exact:true})).toBeVisible();
 await page.getByRole('combobox',{name:'Művelet',exact:true}).selectOption('kick');await expect(page.getByRole('button',{name:'Művelet ellenőrzése',exact:true})).toBeDisabled();await expect(page.getByRole('status').filter({hasText:'Ehhez a művelethez a karakternek a világban kell lennie.'})).toBeVisible();await page.getByRole('combobox',{name:'Művelet',exact:true}).selectOption('revive');await expect(page.getByRole('button',{name:'Művelet ellenőrzése',exact:true})).toBeDisabled();await page.getByRole('combobox',{name:'Művelet',exact:true}).selectOption('unstuck');await page.getByRole('button',{name:'Művelet ellenőrzése',exact:true}).click();
 await page.screenshot({path:'artifacts/admin-character-preview.png',fullPage:true});
 for(const width of [320,390]){await page.setViewportSize({width,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}
 await page.screenshot({path:'artifacts/admin-character-preview-mobile.png',fullPage:true});await page.getByRole('button',{name:'Menü',exact:true}).click();await expect(page.getByRole('navigation',{name:'Admin navigáció'})).toBeVisible();await page.getByRole('button',{name:'Menü',exact:true}).click();await page.getByRole('combobox',{name:'Realm',exact:true}).selectOption('2');await expect(page.locator('.character-target')).toHaveCount(0);await expect(page.locator('.preview')).toHaveCount(0);await expect(page.getByRole('button',{name:'Művelet ellenőrzése',exact:true})).toBeDisabled();await page.getByRole('combobox',{name:'Realm',exact:true}).selectOption('1');await page.setViewportSize({width:1440,height:1000});
 for(const route of ['services','pricing','commerce','payments','realms','rewards','appearance','accounts','operations']){await page.goto('/admin/'+route);await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.getByRole('heading',{level:1})).toBeVisible();await expect(page.locator('.error-boundary')).toHaveCount(0);await page.screenshot({path:'artifacts/admin-'+route+'.png',fullPage:true});await page.setViewportSize({width:390,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:'artifacts/admin-'+route+'-mobile.png',fullPage:true});await page.setViewportSize({width:1440,height:1000});}
});

test('NativeRewardAndAppearanceFormsShowAndPersistSavedValues',async({page})=>{
 const token=access(),initial=bootstrap(token).admin.settings;await login(page);
 try{
  await page.goto('/admin/rewards');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();const mode=page.getByLabel('Jóváírás módja');await expect(mode).toHaveValue(String(initial.automaticRewards));
  for(const automatic of [false,true]){await mode.selectOption(String(automatic));await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.automaticRewards).toBe(automatic);await page.reload();await expect(page.getByLabel('Jóváírás módja')).toHaveValue(String(automatic));await page.screenshot({path:'artifacts/admin-rewards-'+(automatic?'auto':'manual')+'.png',fullPage:true});}
  await page.goto('/admin/appearance');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.getByLabel('Portál neve',{exact:true}).fill(initial.portalTitle+' · UI próba');await page.getByLabel('Regisztráció engedélyezése').uncheck();await page.getByRole('button',{name:'Portálbeállítások mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A beállítások mentve.');await page.reload();await expect(page.getByLabel('Portál neve',{exact:true})).toHaveValue(initial.portalTitle+' · UI próba');await expect(page.getByLabel('Regisztráció engedélyezése')).not.toBeChecked();
 }finally{const saved=bootstrap(token).admin.settings;expect(command(token,{operation:'SaveSettings',settings:{...initial,revision:saved.revision},reason:'Restore after UI form persistence check'}).status).toBe(200);}
 await page.goto('/admin/operations');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.locator('.admin-operations tbody tr')).toHaveCount(10);const first=await page.locator('.admin-operations tbody tr').first().innerText();await page.getByRole('button',{name:'Következő oldal',exact:true}).click();await expect(page.locator('.admin-operations tbody tr').first()).not.toHaveText(first);await expect(page.getByRole('status')).toContainText('2/');
 await page.getByRole('button',{name:'Adminelőzmények',exact:true}).click();await expect(page.locator('.admin-audit .order')).toHaveCount(10);await expect(page.locator('.admin-audit')).not.toContainText('SaveSettings');await page.screenshot({path:'artifacts/admin-audit.png',fullPage:true});await page.setViewportSize({width:390,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:'artifacts/admin-audit-mobile.png',fullPage:true});
 await page.locator('select[name=language]').selectOption('en');await page.locator('.language-picker button').click();await expect(page.locator('html')).toHaveAttribute('lang','en');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.getByRole('button',{name:'Admin history',exact:true}).click();await expect(page.locator('.admin-audit')).toContainText('Portal settings');await expect(page.locator('.admin-audit')).toContainText('Settings saved.');await expect(page.locator('.admin-audit')).not.toContainText('SaveSettings');for(const action of ['Appearance change','Race Change','Faction Change'])await expect(page.locator('.admin-audit').getByRole('heading',{name:action,exact:true})).toBeVisible();await expect(page.locator('.admin-audit')).not.toContainText(/Kinézetmódosítás|Fajváltás|Frakcióváltás/);await expect(page.locator('.admin-audit')).toContainText('Portal admin regression fixture');await page.screenshot({path:'artifacts/admin-audit-mobile-en.png',fullPage:true});await page.getByRole('button',{name:'Character actions',exact:true}).click();for(const action of ['Appearance change','Race Change','Faction Change'])await expect(page.locator('.admin-operations strong').filter({hasText:new RegExp('^'+action+'$')})).toBeVisible();
});

test('NativeAdditionalAdminFormsSaveAndReloadTheirOwnPolicies',async({page})=>{
 const token=access(),initial=bootstrap(token).admin.settings;const provider=initial.providers.find(p=>p.id!=='dummy'&&!p.hasCredentials);expect(provider).toBeTruthy();
 try{
  await login(page);await page.locator('nav a[href="/admin/rewards"]').click();await page.getByLabel('Szervernap időzónája',{exact:true}).fill('Europe/Budapest');await page.getByRole('combobox',{name:'Napváltás órája',exact:true}).selectOption('6');await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.policies.rewardResetHour).toBe(6);await page.reload();await expect(page.getByLabel('Szervernap időzónája',{exact:true})).toHaveValue('Europe/Budapest');await expect(page.getByRole('combobox',{name:'Napváltás órája',exact:true})).toHaveValue('6');
  await page.getByLabel('Szervernap időzónája',{exact:true}).fill('invalid/timezone');await page.getByRole('combobox',{name:'Napváltás órája',exact:true}).selectOption('7');await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();await expect(page.getByRole('alert')).toContainText('Érvényes szervernap-időzóna szükséges.');await expect(page.getByLabel('Szervernap időzónája',{exact:true})).toHaveValue('invalid/timezone');await expect(page.getByRole('combobox',{name:'Napváltás órája',exact:true})).toHaveValue('7');await page.screenshot({path:'artifacts/admin-reward-validation.png',fullPage:true});await page.setViewportSize({width:390,height:844});await page.screenshot({path:'artifacts/admin-reward-validation-mobile.png',fullPage:true});await page.setViewportSize({width:1440,height:1000});await page.getByLabel('Szervernap időzónája',{exact:true}).fill('Europe/Budapest');
  await page.getByRole('combobox',{name:'Napváltás órája',exact:true}).selectOption('7');await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.policies.rewardResetHour).toBe(7);await page.getByRole('combobox',{name:'Napváltás órája',exact:true}).selectOption('8');await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.policies.rewardResetHour).toBe(8);
  await page.locator('nav a[href="/admin/commerce"]').click();await page.getByLabel('Pets',{exact:true}).uncheck();await page.getByRole('button',{name:'Piaci szabály mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.policies.storePets).toBe(false);await page.getByRole('combobox',{name:'Cél profession skill',exact:true}).selectOption('375');await page.getByRole('button',{name:'Profession és recipe szabályok mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.policies.professionTargetSkill).toBe(375);expect(bootstrap(token).admin.settings.policies.storePets).toBe(false);
  await page.locator('nav a[href="/admin/payments"]').click();let details=page.locator('.provider-settings').filter({has:page.locator('summary').filter({hasText:provider.name})});await details.locator('summary').click();await details.getByLabel('Client ID / Merchant ID',{exact:true}).fill('UI-merchant-fixture');await details.getByLabel('Új provider secret',{exact:true}).fill('ui-only-provider-secret');await page.getByRole('button',{name:'Providerbeállítások mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.providers.find(p=>p.id===provider.id).hasCredentials).toBe(true);await page.reload();details=page.locator('.provider-settings').filter({has:page.locator('summary').filter({hasText:provider.name})});await details.locator('summary').click();await expect(details.getByLabel('Új provider secret',{exact:true})).toHaveValue('');await expect(details.getByLabel('Client ID / Merchant ID',{exact:true})).toHaveValue('UI-merchant-fixture');
  await details.getByLabel('Tárolt provider secret törlése',{exact:true}).check();await page.getByRole('button',{name:'Providerbeállítások mentése',exact:true}).click();await expect.poll(()=>bootstrap(token).admin.settings.providers.find(p=>p.id===provider.id).hasCredentials).toBe(false);
 }finally{const saved=bootstrap(access()).admin.settings;expect(command(access(),{operation:'SaveSettings',settings:{...initial,revision:saved.revision},providerCredentials:[{providerId:provider.id,clear:true}],reason:'Restore UI policy fixture'}).status).toBe(200);}
});

test('NativePublicUiShowsPortalIdentityRealMediaAndNoImplementationBanners',async({page})=>{
 const errors=[];page.on('pageerror',e=>errors.push(e.message));const missing=[];page.on('response',r=>{if(r.url().includes('/media/client/')&&r.status()>=400)missing.push(r.url());});
 await page.setViewportSize({width:1440,height:1000});await page.goto('/');await expect(page.getByRole('heading',{level:1})).toHaveText("Mortoize's WotLK teszt szervere");
 for(const route of ['/','/status','/armory','/armory/1/4']){await page.goto(route);await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.locator('.portal')).not.toContainText(/RealmPortal\.Function|SOAP|SQL|HELYI médiacsomag|natív projekció/);}
 await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});await expect.poll(()=>page.locator('img[data-media-icon=true]').count(),{timeout:30000}).toBeGreaterThan(10);
 await page.locator('.viewer-settings summary').click();await page.getByRole('button',{name:'Animáció indítása / szünet',exact:true}).click();const canvas=page.locator('.model-canvas canvas'),before=await canvas.screenshot();await page.getByRole('button',{name:'Forgatás balra',exact:true}).click();await expect.poll(async()=>Buffer.compare(await canvas.screenshot(),before)).not.toBe(0);await page.getByRole('button',{name:'Forgatás jobbra',exact:true}).click();
 await page.mouse.move(0,0);await page.screenshot({path:'artifacts/admin-armory-real-media.png',fullPage:true});await page.setViewportSize({width:390,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:'artifacts/admin-armory-real-media-mobile.png',fullPage:true});
 await page.setViewportSize({width:1440,height:1000});await page.getByRole('link',{name:/Glorenzelg/}).click();await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});await page.mouse.move(0,0);await page.locator('.viewer-settings summary').click();await page.getByRole('button',{name:'Animáció indítása / szünet',exact:true}).click();await expect(page.locator('.model-state')).toHaveCount(0);await page.screenshot({path:'artifacts/admin-item-real-media.png',fullPage:true});await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready');await expect(page.locator('.item-tooltip')).toContainText('+114 Expertise Rating');
 expect(errors).toEqual([]);expect(missing).toEqual([]);
});

test('NativeAdminJournalSurvivesFunctionsRestart',async({page})=>{
 await login(page);await page.goto('/admin/characters');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const before=bootstrap(access()).admin;expect(control({action:'restart-functions'}).restarted).toBe(true);
 await expect.poll(()=>{try{return call('GET','/runtime').status;}catch{return 0;}},{timeout:60000}).toBe(200);
 await page.getByRole('combobox',{name:/Karakter keresése/}).fill(character.name+'x');await expect(page.getByRole('alert')).toHaveText('A munkamenet lejárt. Jelentkezz be újra.');await expect(page.locator('.error-boundary')).toHaveCount(0);await page.getByRole('button',{name:'Belépés',exact:true}).click();await expect(page).toHaveURL(/\/admin\/login/);await expect(page.locator('[name=password]')).toBeVisible();
 const after=bootstrap(access()).admin;expect(after.settings).toEqual(before.settings);expect(after.operations).toEqual(before.operations);expect(after.audit).toEqual(before.audit);
});

test('NativeCharacterAutocompleteIsCaseInsensitiveForNamesAndAccounts',()=>{
 const token=access();for(const q of [character.name.toLowerCase(),character.name.toUpperCase(),name.toLowerCase(),name.toUpperCase()]){const r=call('GET','/characters?realm=1&q='+q,undefined,token);expect(r.status).toBe(200);expect(r.body.map(c=>c.id)).toContain(character.guid);}
});
test('NativeArmoryBotPolicyIncludesSearchRankingCountsAndDirectDetail',()=>{
 const token=access(),initial=bootstrap(token).admin.settings;control({action:'bot',name});
 try{for(const visible of [true,false]){const settings=bootstrap(token).admin.settings;expect(command(token,{operation:'SaveSettings',settings:{...settings,policies:{...settings.policies,showArmoryBots:visible}},reason:'Bot visibility regression fixture'}).status).toBe(200);for(const sort of ['name','ilvl']){const result=call('GET','/armory?realm=1&search='+character.name+'&sort='+sort);expect(result.status).toBe(200);expect(result.body.total).toBe(visible?1:0);if(visible)expect(result.body.rows[0]).toMatchObject({id:character.guid,isBot:true});}expect(call('GET','/armory/1/'+character.guid).status).toBe(visible?200:404);}}
 finally{control({action:'bot',name,enabled:false});const settings=bootstrap(token).admin.settings;expect(command(token,{operation:'SaveSettings',settings:{...initial,revision:settings.revision},reason:'Restore bot policy fixture'}).status).toBe(200);}
});
test('NativePlayerUnstuckChecksOwnershipRevisionCooldownAndResurrectsDeadClone',async()=>{
 const target=control({action:'clone',name}),token=access();const before=bootstrap(token).characters.find(c=>c.id===target.guid);control({action:'deadclone',name,guid:target.guid});
 const stale=command(token,{operation:'Unstuck',characterId:target.guid,expectedRevision:before.revision});expect(stale.status).toBe(409);
 const snapshot=bootstrap(token),dead=snapshot.characters.find(c=>c.id===target.guid);expect(dead).toMatchObject({online:false,isDead:true,resurrectionPending:false});expect(control({action:'charfacts',name,guid:target.guid}).corpses).toBe('1');
 const request={requestId:crypto.randomUUID(),realmId:'1',operation:'Unstuck',characterId:target.guid,expectedRevision:dead.revision};const done=call('POST','/commands',request,token);expect(done.status).toBe(200);expect(call('POST','/commands',request,token).status).toBe(200);
 await expect.poll(()=>Number(control({action:'charfacts',name,guid:target.guid}).at_login)&0x800).toBe(0x800);expect(control({action:'charfacts',name,guid:target.guid}).corpses).toBe('0');
 const after=bootstrap(token);expect(after.wallet).toEqual(snapshot.wallet);const changed=after.characters.find(c=>c.id===target.guid);expect(changed.resurrectionPending).toBe(true);expect(Date.parse(changed.unstuckAvailableAt)).toBeGreaterThan(Date.now());expect(command(token,{operation:'Unstuck',characterId:target.guid,expectedRevision:changed.revision}).status).toBe(409);expect(command(token,{operation:'Unstuck',characterId:'4'}).status).toBe(404);
});
test('NativeDummyPaymentCreditsExactlyOnceAndCurrencyIsAdminSelectable',async({page})=>{
 const token=access(),initial=bootstrap(token).admin.settings;
 try{const settings={...initial,payments:{currency:'HUF',packages:[{id:'test-huf',name:'Test HUF pack',shards:'25',amount:'1500',enabled:false}]},providers:initial.providers.map(p=>p.id==='dummy'?{...p,enabled:true}:p)};expect(command(token,{operation:'SaveSettings',settings,reason:'Payment regression fixture'}).status).toBe(200);
 const r={requestId:crypto.randomUUID(),providerId:'dummy',shards:'9007199254740993'};const a=call('POST','/payments/start',r,token);expect(a.status).toBe(200);expect(a.body).toMatchObject({providerId:'dummy',currency:'HUF',status:'completed',isTest:true,shards:r.shards});expect(call('POST','/payments/start',r,token).body.id).toBe(a.body.id);expect(call('POST','/payments/start',{...r,shards:'11'},token).status).toBe(409);const catalog=call('GET','/payments',undefined,token);expect(catalog.status).toBe(200);expect(catalog.body.wallet.total).toBe(r.shards);expect(catalog.body.ledger).toHaveLength(1);expect(JSON.stringify(catalog.body)).not.toMatch(/secret|merchant|connectionString/i);
 expect((await page.request.post('/payments/webhook/stripe',{data:'{}'})).status()).toBe(400);expect((await page.request.post('/payments/webhook/unknown',{data:'{}'})).status()).toBe(404);await page.goto('/login');await page.locator('[name=account]').fill(name);await page.locator('[name=password]').fill(password);await page.locator('form[action="/auth/login"] button').click();await page.goto('/wallet');await expect.poll(async()=> (await page.locator('.summary-grid strong').first().innerText()).replace(/[^0-9]/g,'')).toBe('9007199254740993');await expect(page.getByRole('button',{name:'SHARD hozzáadása',exact:true})).toBeVisible();await expect(page.getByRole('alert')).toHaveCount(0);await page.screenshot({path:'artifacts/native-wallet-followup.png',fullPage:true});
 }finally{const current=bootstrap(token).admin.settings;expect(command(token,{operation:'SaveSettings',settings:{...initial,revision:current.revision},reason:'Restore payment fixture'}).status).toBe(200);}
});


test('NativePaymentCredentialsValidateEnvironmentAndStayWriteOnly',()=>{
 const token=access(),initial=bootstrap(token).admin.settings;const stripe=initial.providers.find(p=>p.id==='stripe');expect(stripe.hasCredentials).toBe(false);expect(stripe.hasWebhookSecret).toBe(false);
 try{const settings={...initial,providers:initial.providers.map(p=>p.id==='stripe'?{...p,enabled:true,environment:'sandbox',clientId:'fixture-merchant'}:p)};const credentials=[{providerId:'stripe',secret:'sk_test_portal_fixture',webhookSecret:'whsec_portal_fixture'}];expect(command(token,{operation:'SaveSettings',settings,providerCredentials:credentials,reason:'Protected payment credential fixture'}).status).toBe(200);const saved=bootstrap(token).admin.settings;expect(saved.providers.find(p=>p.id==='stripe')).toMatchObject({enabled:true,hasCredentials:true,hasWebhookSecret:true,environment:'sandbox'});expect(JSON.stringify(saved)).not.toContain('sk_test_portal_fixture');expect(JSON.stringify(saved)).not.toContain('whsec_portal_fixture');expect(command(token,{operation:'SaveSettings',settings:saved,providerCredentials:[{providerId:'stripe',secret:'sk_live_wrong_environment'}]}).status).toBe(400);expect(command(token,{operation:'SaveSettings',settings:saved,providerCredentials:[{providerId:'stripe',clearWebhook:true}]}).status).toBe(400);expect(bootstrap(token).admin.settings).toEqual(saved);}
 finally{const current=bootstrap(token).admin.settings;expect(command(token,{operation:'SaveSettings',settings:{...initial,revision:current.revision},providerCredentials:[{providerId:'stripe',clear:true,clearWebhook:true}],reason:'Restore protected payment fixture'}).status).toBe(200);}
});

test('NativeCharacterRefreshPreservesAdminAndFastForwardDrafts',async({page})=>{
 const token=access(),accountId=bootstrap(token).account.accountId;await login(page);await page.goto('/admin/characters');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.getByRole('combobox',{name:/Karakter keresése/}).fill(character.name);await page.getByRole('option').filter({hasText:character.name}).click();const action=page.getByRole('combobox',{name:'Művelet',exact:true});const reason=page.getByLabel('Adminisztrátori indok');await reason.fill('Draft preservation regression fixture');await action.selectOption('level');const targetLevel=page.getByLabel('Új szint',{exact:true});await targetLevel.fill('78');await page.getByRole('button',{name:'Művelet ellenőrzése',exact:true}).click();await expect(page.locator('.preview')).toBeVisible();
 const update=quote(token,'level',{actionOptions:{level:71}});expect(update.status).toBe(200);expect(command(token,{operation:'CharacterAction',quoteId:update.body.id}).status).toBe(200);await expect(page.locator('.character-target')).toContainText('71',{timeout:15000});await expect(targetLevel).toHaveValue('78');await expect(reason).toHaveValue('Draft preservation regression fixture');await expect(page.locator('.preview')).toHaveCount(0);
 await action.selectOption('ff');const account=page.getByRole('textbox',{name:'WotLK account',exact:true});await expect(account).toHaveValue(accountId);await page.getByRole('combobox',{name:'FastForward mód',exact:true}).selectOption('prepare');await account.fill(name);await page.getByRole('combobox',{name:'Class',exact:true}).selectOption('mage');await page.getByRole('combobox',{name:'Célszint',exact:true}).selectOption('80');await page.getByRole('combobox',{name:'Gearkészlet',exact:true}).selectOption('heroic');await page.getByRole('combobox',{name:'Spec',exact:true}).selectOption('Frost');await page.getByRole('button',{name:'FastForward művelet ellenőrzése',exact:true}).click();await expect(page.locator('.preview')).toContainText(name);
 const next=quote(token,'level',{actionOptions:{level:72}});expect(next.status).toBe(200);expect(command(token,{operation:'CharacterAction',quoteId:next.body.id}).status).toBe(200);await expect(page.locator('.character-target')).toContainText('72',{timeout:15000});await expect(page.getByRole('combobox',{name:'FastForward mód',exact:true})).toHaveValue('prepare');await expect(account).toHaveValue(name);await expect(page.getByRole('combobox',{name:'Class',exact:true})).toHaveValue('mage');await expect(page.getByRole('combobox',{name:'Célszint',exact:true})).toHaveValue('80');await expect(page.getByRole('combobox',{name:'Gearkészlet',exact:true})).toHaveValue('heroic');await expect(page.getByRole('combobox',{name:'Spec',exact:true})).toHaveValue('Frost');await expect(reason).toHaveValue('Draft preservation regression fixture');await expect(page.locator('.preview')).toHaveCount(0);await page.screenshot({path:'artifacts/native-ff-preserved-prepare.png',fullPage:true});
 await page.getByRole('combobox',{name:'FastForward mód',exact:true}).selectOption('apply');await expect(account).toHaveValue(accountId);await expect(account).toHaveAttribute('readonly','');await expect(page.getByRole('combobox',{name:'Spec',exact:true})).toHaveValue('Blood tank');await page.getByRole('combobox',{name:'Spec',exact:true}).selectOption('Frost');await page.getByRole('button',{name:'FastForward művelet ellenőrzése',exact:true}).click();await expect(page.locator('.preview')).toContainText(character.name);await expect(page.locator('.preview')).toContainText('Frost');await page.screenshot({path:'artifacts/native-ff-apply-target.png',fullPage:true});
});
