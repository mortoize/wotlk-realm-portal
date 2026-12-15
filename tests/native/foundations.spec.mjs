import { test, expect } from '@playwright/test';
import { randomBytes, createHmac } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { readFileSync } from 'node:fs';

const controlPath=fileURLToPath(new URL('./control.py',import.meta.url)).replaceAll('\\','/').replace(/^([A-Za-z]):/,(_,drive)=>'/mnt/'+drive.toLowerCase());
function control(data){return JSON.parse(execFileSync('wsl.exe',['-e','python3',controlPath],{input:JSON.stringify(data),encoding:'utf8',timeout:90000,windowsHide:true}));}
const name='RP'+randomBytes(6).toString('hex').toUpperCase(),password='P!'+randomBytes(6).toString('hex');
const service='operator-internal-key';
const api=Object.fromEntries(['get','post'].map(method=>[method,async(path,options={})=>{const r=control({action:'api',method:method.toUpperCase(),path,...options});return{status:()=>r.status,json:async()=>r.body};}]));
const headers=(token)=>({'X-Portal-Service-Key':service,...(token?{Authorization:'Bearer '+token}:{})});
const login=(request,extra={})=>api.post('/auth/login',{headers:headers(),data:{account:name,password,area:'player',code:'',...extra}});
async function token(request,extra={}){const response=await login(request,extra);expect(response.status()).toBe(200);return(await response.json()).sessionToken;}
function totp(){const counter=Buffer.alloc(8);counter.writeBigUInt64BE(BigInt(Math.floor(Date.now()/30000)));const hash=createHmac('sha1','12345678901234567890').update(counter).digest(),offset=hash[19]&15;return String((hash.readUInt32BE(offset)&0x7fffffff)%1000000).padStart(6,'0');}

test.beforeAll(async({request})=>{
 const response=await api.post('/auth/register',{headers:headers(),data:{account:name,password,confirmPassword:password,isAdmin:true,gmlevel:3,accountId:'9001'}});expect(response.status()).toBe(201);
 control({action:'track',name});
});
test.afterAll(()=>{expect(control({action:'cleanup'}).remaining).toBe(0);});
test.beforeEach(()=>{control({action:'gm',name,realm:1,enabled:false});control({action:'ban',name,enabled:false});control({action:'totp',name,value:'none'});});

test('NativeStatusReportsActualRealmAvailability',async({request})=>{
 const runtime=await(await api.get('/runtime',{headers:headers()})).json();expect(runtime).toMatchObject({mode:'native',nativeConnections:true,registrationEnabled:true,achievementsAvailable:true});
 const status=await(await api.get('/status',{headers:headers()})).json();expect(status).toMatchObject({mode:'native',nativeConnections:true});expect(status.realms.map(r=>[r.id,r.online])).toEqual([['1',true],['2',false],['3',false]]);
 expect(JSON.stringify(status)).not.toMatch(/172\.20|soapHost|password|connectionString/);
 const ready=await request.get('/health/ready');expect(ready.status()).toBe(200);expect(await ready.json()).toMatchObject({mode:'native',nativeConnections:true});
});

test('NativeRegistrationCreatesOnlyACompatiblePlayerAccount',async({request})=>{
 expect(control({action:'facts',name})).toMatchObject({username:name,saltBytes:'32',verifierBytes:'32',expansion:'2',gmRows:0,realmRows:3});
 const duplicate=await api.post('/auth/register',{headers:headers(),data:{account:name,password,confirmPassword:password,isAdmin:true}});expect(duplicate.status()).toBe(409);
 for(const change of [{account:'bad name'},{password:'short',confirmPassword:'short'},{confirmPassword:'different'},{email:'invalid@@mail'},{password:'abcdefghijklmnoöö',confirmPassword:'abcdefghijklmnoöö'}]){
  expect((await api.post('/auth/register',{headers:headers(),data:{account:'RP'+randomBytes(6).toString('hex').toUpperCase(),password,confirmPassword:password,...change}})).status()).toBe(400);
 }
 expect(control({action:'facts',name}).gmRows).toBe(0);
});

test('NativeRegisteredAccountAuthenticatesWithTheRealGameAuthserver',()=>{
 expect(control({action:'gameproof',name,password})).toEqual({authenticated:true,mutualProofVerified:true,realmCount:1,worldEntered:false});
});

test('NativeLoginRequiresCredentialsAndKeepsPlayerDataPrivate',async({request})=>{
 for(const change of [{password:'Wrong123!'},{account:'ABSENT_'+randomBytes(3).toString('hex')},{area:'admin'},{area:'unknown'}])expect((await login(request,change)).status()).toBe(401);
 const access=await token(request,{account:name.toLowerCase(),password:password.toLowerCase()});
 expect((await api.get('/bootstrap')).status()).toBe(401);
 expect((await api.get('/bootstrap',{headers:{...headers(),'X-Demo-Account':'9001','X-Demo-Role':'admin'}})).status()).toBe(401);
 const snapshot=await(await api.get('/bootstrap',{headers:headers(access)})).json();expect(snapshot.account).toMatchObject({name,isAdmin:false});expect(snapshot.characters).toEqual([]);expect(snapshot).not.toHaveProperty('admin');expect(snapshot.account).not.toHaveProperty('sessionToken');
 expect((await api.get('/characters?q=aa',{headers:headers(access)})).status()).toBe(403);
 expect((await api.post('/commands',{headers:headers(access),data:{requestId:crypto.randomUUID(),operation:'TopUp',amount:'100'}})).status()).toBe(403);
 expect((await api.post('/auth/logout',{headers:headers(access)})).status()).toBe(200);expect((await api.get('/auth/session',{headers:headers(access)})).status()).toBe(401);
});

test('NativeGmAuthorityIsRealmScopedAndRevokedImmediately',async({request})=>{
 control({action:'gm',name,realm:1});const access=await token(request,{area:'admin'});
 const snapshot=await(await api.get('/bootstrap',{headers:headers(access)})).json();expect(snapshot.account.isAdmin).toBe(true);expect(snapshot.admin.characterCount).toBeGreaterThan(0);expect(snapshot.realms.map(r=>r.id)).toEqual(['1']);expect(snapshot.admin.characters).toEqual([]);
 const fixture=control({action:'character'}),results=await(await api.get('/characters?q='+encodeURIComponent(fixture.name)+'&realm=1',{headers:headers(access)})).json();expect(results.some(c=>c.id===fixture.guid)).toBe(true);expect(results.length).toBeLessThanOrEqual(12);
 expect((await api.get('/characters?q=aa&realm=2',{headers:headers(access)})).status()).toBe(403);
 control({action:'gm',name,realm:1,enabled:false});expect((await api.get('/bootstrap',{headers:headers(access)})).status()).toBe(401);expect((await login(request,{area:'admin'})).status()).toBe(401);
});

test('NativeBanAndTotpChangesInvalidateSessions',async({request})=>{
 const access=await token(request);control({action:'ban',name,enabled:true});expect((await api.get('/auth/session',{headers:headers(access)})).status()).toBe(401);expect((await login(request)).status()).toBe(401);control({action:'ban',name,enabled:false});
 const previous=await token(request);control({action:'totp',name,value:'rfc'});expect((await api.get('/auth/session',{headers:headers(previous)})).status()).toBe(401);
 expect((await login(request)).status()).toBe(401);expect((await login(request,{code:'invalid'})).status()).toBe(401);expect((await login(request,{code:totp()})).status()).toBe(200);
 control({action:'totp',name,value:'empty'});expect((await login(request,{code:totp()})).status()).toBe(401);
});

test('NativeArmoryPagesExcludeBotsAndMatchStoredEquipment',async({request})=>{
 control({action:'gm',name,realm:-1});const admin=await token(request,{area:'admin'});const saved=await(await api.get('/bootstrap',{headers:headers(admin)})).json();const initial=saved.admin.settings;expect((await api.post('/commands',{headers:headers(admin),data:{requestId:crypto.randomUUID(),operation:'SaveSettings',settings:{...initial,policies:{...initial.policies,showArmoryBots:false}}}})).status()).toBe(200);
 try{
 const fixture=control({action:'character'});
 const get=async(path)=>{const response=await api.get(path,{headers:headers()});expect(response.status()).toBe(200);return response.json();};
 const facts=control({action:'publicfacts'});expect((await api.get('/armory/1/'+facts.bot.guid,{headers:headers()})).status()).toBe(404);const botSearch=await get('/armory?realm=1&search='+encodeURIComponent(facts.bot.name));expect(botSearch.rows).toEqual([]);const first=await get('/armory?realm=1&page=1&pageSize=10'),second=await get('/armory?realm=1&page=2&pageSize=10');expect(first.total).toBe(facts.humans.length);expect(first.rows.map(r=>r.id)).toEqual(facts.humans.slice(0,10).map(r=>r.guid));expect(second.page).toBe(Math.min(2,first.pages));
 const filtered=await get('/armory?realm=1&search='+encodeURIComponent(fixture.name));expect(filtered.rows.some(r=>r.id===fixture.guid)).toBe(true);
 const detail=await get('/armory/1/'+fixture.guid);expect(detail).toMatchObject({synthetic:false,hero:{id:fixture.guid,name:fixture.name,level:Number(fixture.level)}});expect(detail.equipment).toHaveLength(19);expect(detail.equipment.filter(s=>s.item)).toHaveLength(fixture.itemCount);expect(detail.talents).toHaveLength(Math.max(1,Math.min(2,Number(fixture.talentGroupsCount))));for(const build of detail.talents){expect(build.active).toBe(build.group===Number(fixture.activeTalentGroup));expect(build.trees).toHaveLength(3);for(const node of build.trees.flatMap(t=>t.nodes).filter(n=>n.rank>0))expect(fixture.talentSpells.some(s=>Number(s.spell)===node.spellId&&(Number(s.specMask)&(1<<build.group))!==0)).toBe(true);}expect(detail.hero.averageItemLevel).toBe(fixture.averageItemLevel);
 expect(detail.equipment.filter(s=>s.item).map(s=>({slot:s.slot,itemId:s.item.itemId})).sort((a,b)=>a.slot-b.slot)).toEqual(fixture.equipment);
 for(const key of ['accountId','gold','homebind','position','password'])expect(detail.hero).not.toHaveProperty(key);
 const equipped=detail.equipment.find(s=>s.item);expect(equipped).toBeTruthy();const item=await get('/items/'+equipped.item.id);expect(item).toMatchObject({synthetic:false,itemId:equipped.item.itemId,name:equipped.item.name,appearanceItemId:equipped.item.itemId});expect(item.itemId).toBeGreaterThan(0);
 expect((await api.get('/armory?search='+encodeURIComponent("' OR 1=1 --"),{headers:headers()})).status()).toBe(200);
 expect((await api.get('/armory?pageSize=100000',{headers:headers()})).status()).toBe(400);
 }finally{const latest=await(await api.get('/bootstrap',{headers:headers(admin)})).json();expect((await api.post('/commands',{headers:headers(admin),data:{requestId:crypto.randomUUID(),operation:'SaveSettings',settings:{...initial,revision:latest.admin.settings.revision}}})).status()).toBe(200);control({action:'gm',name,realm:-1,enabled:false});}

});

test('NativeHttpsUiRegistersLogsInAndHidesUnconnectedActions',async({page,context})=>{
 await page.setViewportSize({width:1440,height:1000});
 const uiName='RP'+randomBytes(6).toString('hex').toUpperCase();
 await page.goto('/register');await page.locator('[name=account]').fill(uiName);await page.locator('[name=password]').fill(password);await page.locator('[name=confirmPassword]').fill(password);await page.locator('form[action="/auth/register"] button').click();await expect(page).toHaveURL(/\/login\?registered=1/);control({action:'track',name:uiName});
 await page.screenshot({path:'artifacts/native-login-success.png',fullPage:true});
 await page.locator('[name=account]').fill(uiName);await page.locator('[name=password]').fill(password);await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page).toHaveURL(/\/account$/);await expect(page.locator('.shell')).toBeVisible();await expect(page.getByText('Ezen a realmen nincs karaktered. Új karaktert a játékban hozhatsz létre.',{exact:true})).toBeVisible();
 const cookie=(await context.cookies()).find(c=>c.name==='rp.player');expect(cookie).toMatchObject({httpOnly:true,secure:true,sameSite:'Strict'});
 await expect(page.getByRole('link',{name:'Store',exact:true})).toHaveCount(0);await expect(page.getByRole('link',{name:'Karakterkezelés',exact:true})).toHaveCount(0);await page.screenshot({path:'artifacts/native-player.png',fullPage:true});
 await page.goto('/store');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.getByText('Ez a szolgáltatás még nem érhető el',{exact:true})).toBeVisible();
 await page.goto('/admin/characters');await expect(page).toHaveURL(/\/admin\/login/);await expect(page.locator('[name=password]')).toBeVisible();
 expect((await page.request.post('/auth/login',{form:{account:name,password,area:'player'}})).status()).toBe(400);
});

test('NativeGmUiSearchShowsActionsAndRendersActualCharacter',async({page})=>{
 await page.setViewportSize({width:1440,height:1000});
 control({action:'gm',name,realm:1});const fixture=control({action:'character'});
 await page.goto('/admin/login');await page.locator('[name=account]').fill(name);await page.locator('[name=password]').fill(password);await page.locator('form[action="/auth/login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto('/admin/characters');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const search=page.getByRole('combobox',{name:/Karakter keresése/});await search.fill(fixture.name);await page.getByRole('option').filter({hasText:fixture.name}).click();await expect(page.getByRole('link',{name:'Publikus Armory-karakterlap'})).toHaveAttribute('href','/armory/1/'+fixture.guid);if(fixture.online==='1')await expect(page.getByRole('button',{name:'Művelet ellenőrzése'})).toBeDisabled();else await expect(page.getByRole('button',{name:'Művelet ellenőrzése'})).toBeEnabled();await page.screenshot({path:'artifacts/native-admin-search.png',fullPage:true});
 await page.getByRole('link',{name:'Publikus Armory-karakterlap'}).click();await expect(page.locator('.paper-doll')).toBeVisible();await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});const stats=page.getByRole('button',{name:'Stats',exact:true});await expect(page.getByRole('button',{name:'Equipment',exact:true})).toHaveAttribute('aria-pressed','true');await stats.click();await expect(stats).toHaveAttribute('aria-pressed','true');const talents=page.getByRole('button',{name:'Talents és specializációk',exact:true});await talents.click();await expect(talents).toHaveAttribute('aria-pressed','true');await expect(stats).toHaveAttribute('aria-pressed','false');await page.getByRole('button',{name:'Equipment',exact:true}).click();await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});await page.mouse.move(0,0);await page.screenshot({path:'artifacts/native-character.png',fullPage:true});
 control({action:'gm',name,realm:1,enabled:false});await page.reload();await expect(page).toHaveURL(/\/armory\//);await page.goto('/admin/characters');await expect(page).toHaveURL(/\/admin\/login/);
});

test('NativeLocalizedFormsAndPublicDataFitDesktopAndMobile',async({page})=>{
 await page.setViewportSize({width:1440,height:1000});await page.goto('/register');await expect(page.locator('[name=account]')).toBeVisible();await page.screenshot({path:'artifacts/native-register-desktop.png',fullPage:true});
 for(const code of ['hu','en','de','es','ru']){
  const locale=JSON.parse(readFileSync(`src/RealmPortal.Web/Localization/${code}.json`,'utf8'));
  await page.locator('select[name=language]').selectOption(code);await page.locator('.language-picker button').click();await expect(page.locator('html')).toHaveAttribute('lang',code);
  await expect(page.getByRole('heading',{name:locale.text['WotLK account regisztráció'],exact:true})).toBeVisible();await expect(page.locator('[name=password]')).toHaveAttribute('maxlength','16');
  await page.setViewportSize({width:320,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);
  if(code==='ru')await page.screenshot({path:'artifacts/native-register-mobile-ru.png',fullPage:true});
 }
 await page.setViewportSize({width:1440,height:1000});await page.goto('/login?error=1');await expect(page.getByRole('alert')).toBeVisible();await page.screenshot({path:'artifacts/native-login-error-ru.png',fullPage:true});
 await page.locator('select[name=language]').selectOption('hu');await page.locator('.language-picker button').click();await page.goto('/status');await expect(page.getByText('Elérhető',{exact:true})).toBeVisible();await page.screenshot({path:'artifacts/native-status.png',fullPage:true});
 await page.goto('/armory');await expect(page.locator('.armory-advanced')).toHaveCount(0);const ranking=page.getByRole('button',{name:'Ranglista',exact:true});await ranking.click();await expect(ranking).toHaveAttribute('aria-pressed','true');await expect(page.locator('th[aria-sort=descending]')).toContainText('iLvl');const list=page.getByRole('button',{name:'Karakterek',exact:true});await list.click();await expect(list).toHaveAttribute('aria-pressed','true');await expect(page.locator('th[aria-sort=ascending]')).toContainText('Karakter');await expect(page.locator('.armory-grid tbody tr').first()).toBeVisible();await page.screenshot({path:'artifacts/native-armory.png',fullPage:true});await page.setViewportSize({width:390,height:844});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:'artifacts/native-armory-mobile.png',fullPage:true});
});
