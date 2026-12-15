import {test,expect} from '@playwright/test';
import {createHmac} from 'node:crypto';
import {mkdir,readFile} from 'node:fs/promises';
const api=process.env.FUNCTIONS_URL||'http://127.0.0.1:17841/api/v1';
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const headers=(id='9001',admin=true)=>({'X-Portal-Service-Key':key,'X-Demo-Account':id,'X-Demo-Role':admin?'admin':'player'});
function bytes(secret){const alphabet='ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';let bits='';for(const c of secret)bits+=alphabet.indexOf(c).toString(2).padStart(5,'0');return Buffer.from(bits.match(/.{8}/g).map(x=>parseInt(x,2)));}
function otp(secret,step=Math.floor(Date.now()/30000)){const counter=Buffer.alloc(8);counter.writeBigUInt64BE(BigInt(step));const hash=createHmac('sha1',bytes(secret)).update(counter).digest();const offset=hash[19]&15;return ((hash.readUInt32BE(offset)&0x7fffffff)%1000000).toString().padStart(6,'0');}
async function login(page,account='FAMILYTEST',code='123456',recovery=''){await page.goto(account==='SERVERADMIN'?'/admin/login':'/login');if(account!=='SERVERADMIN')await page.locator('[name=account]').selectOption(account);await page.locator('[name=code]').fill(code);if(recovery){await page.getByText('Elveszett az authenticatorom',{exact:true}).click();await page.locator('[name=recoveryCode]').fill(recovery);}await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function capture(page,name){const dir='.impeccable/review/security-feedback';await mkdir(dir,{recursive:true});await page.screenshot({path:`${dir}/${name}.png`,fullPage:true,animations:'disabled'});}
async function securityReady(page){await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.locator('.security-proof').getByLabel('Jelenlegi WotLK-jelszó',{exact:true})).toBeVisible();}
async function enroll(page){await securityReady(page);await capture(page,`security-${new URL(page.url()).pathname.includes('admin')?'admin':'player'}`);await page.locator('.security-proof').getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('DemoPass123!');await page.getByRole('button',{name:/^(TOTP beállítása|Authenticator cseréje)$/}).click();await expect(page.getByRole('heading',{name:'Authenticator párosítása'})).toBeVisible();await capture(page,'security-qr');await page.setViewportSize({width:390,height:900});await capture(page,'security-qr-mobile');await page.setViewportSize({width:1280,height:900});const secret=await page.getByLabel('Kézi párosítási kulcs',{exact:true}).inputValue();await page.getByLabel('Az alkalmazás hatjegyű kódja',{exact:true}).fill(otp(secret));await page.getByRole('button',{name:'TOTP aktiválása'}).click();await expect(page.locator('.recovery-code-list li')).toHaveCount(10);await capture(page,'security-recovery');await page.setViewportSize({width:390,height:900});await capture(page,'security-recovery-mobile');await page.setViewportSize({width:1280,height:900});const codes=await page.locator('.recovery-code-list code').allTextContents();const downloaded=page.waitForEvent('download');await page.getByRole('button',{name:'Recovery kódok letöltése · TXT',exact:true}).click();const file=await downloaded;expect(file.suggestedFilename()).toBe('realmportal-recovery-codes.txt');const text=await readFile(await file.path(),'utf8');for(const code of codes)expect(text).toContain(code);expect(text).toContain('WotLK account');expect(text).toContain('egyszer használható');return{secret,recovery:codes[0]};}
async function disable(request,id,secret,lastStep=-1){let now=Math.floor(Date.now()/30000);const step=Math.max(now+1,lastStep+1);if(step>now+1)await expect.poll(()=>Math.floor(Date.now()/30000),{timeout:35000,intervals:[500]}).toBeGreaterThanOrEqual(step-1);const response=await request.post(api+'/security/actions',{headers:headers(id,id==='9001'),data:{action:2,password:'DemoPass123!',code:otp(secret,step)}});expect(response.status()).toBe(200);}

test.beforeAll(async({request})=>{const runtime=await request.get(api+'/runtime',{headers:headers()});expect((await runtime.json()).mode).toBe('dummy');});

test('AnonymousSetupRedactsConfigurationAndSecurityRequiresLogin',async({page,request})=>{
 const setup=await request.get(api+'/setup',{headers:{'X-Portal-Service-Key':key}});expect(await setup.json()).toMatchObject({authorized:false,checks:[]});
 expect((await request.post(api+'/setup',{headers:{'X-Portal-Service-Key':key},data:{action:'admin-begin',account:'ATTACKER'}})).status()).toBe(403);
 expect((await request.get(api+'/security/mail',{headers:headers('102',false)})).status()).toBe(403);
 await page.goto('/setup');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.getByLabel('Egyszer használatos telepítési kulcs',{exact:true})).toBeVisible();await capture(page,'setup-owner-desktop');await page.getByLabel('Egyszer használatos telepítési kulcs',{exact:true}).fill('0'.repeat(64));await page.getByRole('button',{name:'Beállítás folytatása'}).click();await expect(page.getByRole('alert')).toContainText('Érvényes telepítési kulcs szükséges.');await capture(page,'setup-owner-error');
 await page.goto('/account/security');await expect(page).toHaveURL(/\/login\?/);
});

test('PlayerTotpEnrollmentRecoveryAndRestrictedSessionAreClickable',async({page,request})=>{
 let enrolled;await login(page);await page.goto('/account/security');await expect(page.getByRole('navigation',{name:'Játékos navigáció'})).toBeVisible();enrolled=await enroll(page);
 try{
  await login(page,'FAMILYTEST','123456',enrolled.recovery);await expect(page).toHaveURL(/\/account\/security$/);await expect(page.getByText('A folytatáshoz állítsd be a TOTP-védelmet. Addig más accountművelet nem végezhető.')).toBeVisible();
  await page.goto('/account');await expect(page).toHaveURL(/\/account\/security/);await securityReady(page);await expect(page.getByRole('navigation',{name:'Játékos navigáció'})).toHaveCount(0);
  const denied=await request.get(api+'/bootstrap',{headers:{...headers('102',false),'X-Demo-Security-Only':'true'}});expect(denied.status()).toBe(403);
  enrolled=await enroll(page);await expect(page.getByRole('heading',{name:'Mentsd el a recovery kódokat'})).toBeVisible();
 }finally{if(enrolled)await disable(request,'102',enrolled.secret);}
});

test('AdminMailProviderTemplatesAndDummyInboxWorkAtMobileAndDesktop',async({page,request})=>{
 await login(page,'SERVERADMIN');await page.goto('/admin/security');const enrolled=await enroll(page);let original;let loginStep;
 try{
  loginStep=Math.floor(Date.now()/30000)+1;await login(page,'SERVERADMIN',otp(enrolled.secret,loginStep));
  const response=await request.get(api+'/security/mail',{headers:headers()});expect(response.status()).toBe(200);original=(await response.json()).settings;
  await page.goto('/admin/mail');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.getByRole('combobox',{name:'Szolgáltató',exact:true})).toBeVisible();
  for(const provider of ['microsoft365','gmail','smtp']){await page.getByRole('combobox',{name:'Szolgáltató',exact:true}).selectOption(provider);await expect(page.getByLabel(provider==='smtp'?'SMTP-szerver':'Client ID',{exact:true})).toBeVisible();await capture(page,`mail-provider-${provider}`);}
  await page.getByRole('combobox',{name:'Szolgáltató',exact:true}).selectOption('dummy');await expect(page.getByText('A Dummy nem küld valódi levelet, és nem igazolhat valódi e-mail-címet. A tesztüzenetek a küldési naplóban olvashatók.')).toBeVisible();await page.getByLabel('Portál publikus címe',{exact:true}).fill('http://localhost:17842');await page.getByRole('button',{name:'Beállítások mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A beállítások mentve.');
  await expect(page.locator('.mail-log-scroll')).toHaveCount(0);await expect(page.locator('.mail-templates')).toHaveCount(0);
  await page.getByRole('link',{name:'Levélsablonok',exact:true}).click();await expect(page).toHaveURL(/\/admin\/mail\/templates$/);
  const editor=page.locator('.mail-templates');
  for(const language of ['hu','en','de','es','ru']){
   await editor.getByRole('combobox',{name:'Levél nyelve',exact:true}).selectOption(language);const subject=editor.getByLabel('Tárgy',{exact:true});const savedSubject=await subject.inputValue();await subject.fill(savedSubject+' [UI '+language+']');await editor.getByRole('button',{name:'Sablonok mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A beállítások mentve.');await editor.getByRole('button',{name:'Előnézet',exact:true}).click();await expect(page.locator('.mail-template-preview')).toContainText('[UI '+language+']');await subject.fill(savedSubject);await editor.getByRole('button',{name:'Sablonok mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A beállítások mentve.');
  }
  await capture(page,'mail-templates-desktop');await page.setViewportSize({width:390,height:1000});await capture(page,'mail-templates-mobile');await page.setViewportSize({width:1280,height:1000});
  await page.getByRole('link',{name:'Beállítások',exact:true}).click();await expect(page).toHaveURL(/\/admin\/mail$/);
  await page.getByLabel('Tesztlevél nyelve',{exact:true}).selectOption('en');
  await page.getByLabel('Tesztlevél címzettje',{exact:true}).fill('a'.repeat(256)+'@example.test');await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();await expect(page.locator('.mail-test-feedback [role=alert]')).toContainText('Érvénytelen e-mail-cím.');await expect(page.getByRole('button',{name:'Tesztlevél küldése',exact:true})).toBeEnabled();
  await page.getByLabel('Tesztlevél címzettje',{exact:true}).fill('synthetic@example.test');await page.getByRole('button',{name:'Tesztlevél küldése',exact:true}).click();
  await expect(page.locator('.mail-test-feedback')).toContainText(/várólistára|Dummy tesztlevél elkészült/);
  await expect(page.locator('.mail-test-feedback')).toContainText('A Dummy tesztlevél elkészült.',{timeout:20000});
  await capture(page,'mail-result-desktop');await page.setViewportSize({width:390,height:1000});await capture(page,'mail-result-mobile');await page.setViewportSize({width:1280,height:1000});
  await page.getByRole('link',{name:'Küldési napló megnyitása',exact:true}).click();await expect(page).toHaveURL(/\/admin\/mail\/log$/);await expect(page.locator('tbody tr').first()).toContainText('Dummy tesztüzenet');
  await page.getByText('Tesztlevél megnyitása',{exact:true}).first().click();await expect(page.locator('.mail-log-scroll .mail-preview').first()).toContainText('Email delivery test');
  const dir='.impeccable/review/security-feedback';await mkdir(dir,{recursive:true});for(const width of [1440,768,390]){await page.setViewportSize({width,height:1000});if(width<880){const region=page.getByRole('region',{name:'Küldési napló',exact:true});await region.focus();expect(await region.evaluate(element=>{element.scrollLeft=element.scrollWidth;return element.scrollLeft>0;})).toBe(true);const box=await region.boundingBox(),details=await page.locator('tbody tr').first().locator('td').last().boundingBox();expect(details.x+details.width).toBeLessThanOrEqual(box.x+box.width+1);await region.evaluate(element=>element.scrollLeft=0);}await page.screenshot({path:`${dir}/mail-${width}.png`,fullPage:true,animations:'disabled'});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}
 }finally{
  if(original){let current=(await(await request.get(api+'/security/mail',{headers:headers()})).json()).settings;let update=await request.post(api+'/security/mail/settings',{headers:headers(),data:{settings:{...current,publicBaseUrl:'http://localhost:17842',provider:'disabled',policy:{...current.policy,adminTotpRequired:false}}}});expect(update.status()).toBe(200);await disable(request,'9001',enrolled.secret,loginStep);current=(await update.json()).settings;update=await request.post(api+'/security/mail/settings',{headers:headers(),data:{settings:{...original,publicBaseUrl:'http://localhost:17842',revision:current.revision}}});expect(update.status()).toBe(200);}
 }
});
