import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
import {mkdir} from 'node:fs/promises';
const api=process.env.FUNCTIONS_URL||'http://127.0.0.1:17841/api/v1';
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const headers={'X-Portal-Service-Key':key,'X-Demo-Account':'101','X-Demo-Role':'player'};
const admin={...headers,'X-Demo-Account':'9001','X-Demo-Role':'admin'};
async function login(page,administrator=false){await page.goto(administrator?'/admin/login':'/login');if(!administrator)await page.locator('[name=account]').selectOption('TESTACCOUNT');await page.locator('[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function capture(page,name){const dir='.impeccable/review/security-feedback';await mkdir(dir,{recursive:true});await page.screenshot({path:`${dir}/${name}.png`,fullPage:true,animations:'disabled'});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}

test('ProfileAvatarBioAndLanguageSaveReloadRemoveAndApplyOnNextLogin',async({page,request})=>{
 const original=await(await request.get(api+'/profile',{headers})).json();
 try{
  expect((await request.get(api+'/profile',{headers:{...headers,'X-Demo-Security-Only':'true'}})).status()).toBe(403);
  await login(page);await page.getByRole('link',{name:'Profil',exact:true}).click();await expect(page.getByRole('heading',{name:'Profil',exact:true})).toBeVisible();
  await page.getByLabel('Megjelenített név',{exact:true}).fill('Mortoize test profile');await page.getByLabel('Bemutatkozás',{exact:true}).pressSequentially('Optional profile bio. <script>plain text</script>',{delay:5});await expect(page.getByLabel('Bemutatkozás',{exact:true})).toBeFocused();
  const picture=await page.evaluate(()=>{const canvas=document.createElement('canvas');canvas.width=640;canvas.height=480;const context=canvas.getContext('2d');context.fillStyle='#542a76';context.fillRect(0,0,640,480);context.fillStyle='#e7c56e';context.fillRect(160,100,320,280);return canvas.toDataURL('image/png').split(',')[1];});
  await page.getByLabel('Avatar feltöltése',{exact:true}).setInputFiles({name:'avatar.png',mimeType:'image/png',buffer:Buffer.from(picture,'base64')});await expect(page.getByRole('img',{name:'Profilkép',exact:true})).toBeVisible();
  await expect(page.getByRole('status')).toContainText('Az avatar előnézete elkészült.');await page.getByRole('button',{name:'Profil mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A profil mentve.');await expect(page.locator('.profile-chip')).toContainText('Mortoize test profile');
  await page.reload();await expect(page.getByLabel('Megjelenített név',{exact:true})).toHaveValue('Mortoize test profile');await expect(page.getByLabel('Bemutatkozás',{exact:true})).toHaveValue('Optional profile bio. <script>plain text</script>');
  expect(await page.getByRole('img',{name:'Profilkép',exact:true}).evaluate(img=>img.naturalWidth<=256&&img.naturalHeight<=256&&img.naturalWidth>0)).toBe(true);
  const stored=await(await request.get(api+'/profile',{headers})).json();expect(stored.avatar).toMatch(/^data:image\/jpeg;base64,/);expect((await(await request.get(api+'/profile',{headers:{...headers,'X-Demo-Account':'102'}})).json()).displayName).not.toBe(stored.displayName);
  for(const width of [1440,768,390]){await page.setViewportSize({width,height:1000});await capture(page,`profile-${width}`);}
  await page.getByRole('button',{name:'Avatar eltávolítása',exact:true}).click();await page.getByLabel('Alapértelmezett nyelv',{exact:true}).selectOption('en');await page.getByRole('button',{name:'Profil mentése',exact:true}).click();await expect(page.getByRole('status')).toContainText('A profil mentve.');
  await expect.poll(async()=>(await(await request.get(api+'/profile',{headers})).json()).language).toBe('en');expect((await(await request.get(api+'/profile',{headers})).json()).avatar).toBe('');
  await login(page);await page.goto('/account/profile');await expect(page.getByRole('heading',{name:'Profile',exact:true})).toBeVisible();await expect(page.getByRole('img',{name:'Profile picture',exact:true})).toHaveCount(0);
 }finally{const current=await(await request.get(api+'/profile',{headers})).json();expect((await request.post(api+'/profile',{headers,data:{...original,revision:current.revision}})).status()).toBe(200);}
});

test('DailyRewardAdminAmountAndRoleShellStayUsableAcrossThemesAndWidths',async({page,request})=>{
 const original=(await(await request.get(api+'/bootstrap',{headers:admin})).json()).admin.settings;
 try{
  await login(page,true);await page.goto('/admin/rewards');await expect(page.getByLabel('Napi jutalom · SHARD',{exact:true})).toBeVisible();await page.getByLabel('Napi jutalom · SHARD',{exact:true}).fill('7');await page.getByRole('button',{name:'Napi szabály mentése',exact:true}).click();
  await expect.poll(async()=>(await(await request.get(api+'/bootstrap',{headers:admin})).json()).admin.settings.policies?.dailyRewardAmount).toBe(7);
  await page.reload();await expect(page.getByLabel('Napi jutalom · SHARD',{exact:true})).toHaveValue('7');
  for(const path of ['/admin/security','/status']){
   await page.setViewportSize({width:1440,height:1000});await page.goto(path);await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(page.getByRole('navigation',{name:'Admin navigáció',exact:true})).toBeVisible();
   for(const width of [1440,768,390]){await page.setViewportSize({width,height:1000});await capture(page,`${path.includes('security')?'admin-security':'admin-status'}-${width}`);}
  }
  await page.setViewportSize({width:1440,height:1000});await login(page);await page.goto('/account/security');await expect(page.getByRole('navigation',{name:'Játékos navigáció',exact:true})).toBeVisible();
  await page.locator('details.demo > summary').click();
  for(const theme of ['dalaran','icecrown','chronicle']){await page.getByRole('combobox',{name:'Sablon',exact:true}).selectOption(theme);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);await capture(page,`player-security-${theme}`);await page.setViewportSize({width:390,height:1000});await capture(page,`player-security-${theme}-mobile`);await page.setViewportSize({width:1440,height:1000});}
  await page.goto('/status');await expect(page.getByRole('navigation',{name:'Játékos navigáció',exact:true})).toBeVisible();await page.setViewportSize({width:390,height:1000});await expect(page.getByRole('button',{name:'Menü',exact:true})).toBeVisible();await capture(page,'player-status-mobile');
 }finally{expect((await request.post(api+'/commands',{headers:admin,data:{requestId:randomUUID(),operation:'SaveSettings',settings:original}})).status()).toBe(200);}
});

test('SessionHeartbeatRefreshesOnlyRecentVisibleActivityAndStopsOnDispose',async({page})=>{
 await page.goto('/');expect((await page.request.get('/auth/session/refresh',{maxRedirects:0})).status()).toBe(302);
 await login(page);expect((await page.request.get('/auth/session/refresh')).status()).toBe(204);
 await page.clock.install();
 await page.evaluate(async()=>{
  window.heartbeatCalls=[];window.realFetch=window.fetch;window.fetch=async(url,options)=>{window.heartbeatCalls.push({url,options});return new Response(null,{status:204});};
  const {start}=await import('/Components/Shared/SessionHeartbeat.razor.js');window.testHeartbeat=start('/auth/session/refresh',1000);
 });
 await page.clock.runFor(500);await page.evaluate(()=>document.dispatchEvent(new Event('input')));await page.clock.runFor(500);await expect.poll(()=>page.evaluate(()=>window.heartbeatCalls.length)).toBe(1);
 await page.clock.runFor(2000);expect(await page.evaluate(()=>window.heartbeatCalls.length)).toBe(1);
 await page.evaluate(()=>{Object.defineProperty(document,'visibilityState',{configurable:true,value:'hidden'});document.dispatchEvent(new Event('pointerdown'));});await page.clock.runFor(1000);expect(await page.evaluate(()=>window.heartbeatCalls.length)).toBe(1);
 await page.evaluate(()=>{Object.defineProperty(document,'visibilityState',{configurable:true,value:'visible'});document.dispatchEvent(new Event('keydown'));});await page.clock.runFor(1000);await expect.poll(()=>page.evaluate(()=>window.heartbeatCalls.length)).toBe(2);
 const calls=await page.evaluate(()=>{window.testHeartbeat.dispose();return window.heartbeatCalls;});expect(calls[0].options).toMatchObject({credentials:'same-origin',cache:'no-store',redirect:'error'});
 await page.evaluate(()=>document.dispatchEvent(new Event('input')));await page.clock.runFor(3000);expect(await page.evaluate(()=>window.heartbeatCalls.length)).toBe(2);
});
