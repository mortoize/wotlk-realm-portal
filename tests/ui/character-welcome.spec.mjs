import {test,expect} from '@playwright/test';
import {mkdir} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';
const fn=process.env.FUNCTIONS_URL;
const admin={'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'9001','X-Demo-Role':'admin'};
const captures='.impeccable/review/service-flow';
async function ready(page){await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function fit(page){expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}

test('CharacterSheetKeepsReadableEquipmentStatsAndAllSectionsAcrossTemplatesAndSizes',async({page})=>{
 await mkdir(captures,{recursive:true});const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('/login');await page.locator('[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await ready(page);await page.goto('/armory/lady/p1');await ready(page);
 for(const theme of ['dalaran','icecrown','chronicle']){
  await page.locator('.header-appearance select').selectOption(theme);
  for(const width of [320,390,768,1440]){
   await page.setViewportSize({width,height:1000});await page.getByRole('button',{name:'Equipment',exact:true}).click();await expect(page.locator('.equipment-slot')).toHaveCount(19);await fit(page);
   const first=page.locator('.equipment-slot .item-link').first();const box=await first.boundingBox();expect(box.height).toBeGreaterThanOrEqual(60);await expect(first).toContainText('Frostwarden Head');
   if(width===390||width===1440)await page.screenshot({path:`${captures}/character-equipment-${theme}-${width}.png`,fullPage:true,animations:'disabled'});
   await page.getByRole('button',{name:'Stats',exact:true}).click();await expect(page.locator('.character-stat-groups')).toContainText('Strength');await expect(page.locator('.character-stat-rows dd').first()).not.toBeEmpty();await fit(page);
   if(width===390||width===1440)await page.screenshot({path:`${captures}/character-stats-${theme}-${width}.png`,fullPage:true,animations:'disabled'});
  }
 }
 for(const [name,target] of [['Talents és specializációk','.spec-build-switch'],['Professions','.profession-group']]){await page.getByRole('button',{name,exact:true}).click();await expect(page.locator(target).first()).toBeVisible();await fit(page);}
 await page.getByRole('button',{name:'Achievements',exact:true}).click();await expect(page.locator('.character-sheet .empty')).toBeVisible();await fit(page);
 expect(errors).toEqual([]);
});

test('WelcomeSettingsSaveInAdminAndPublicGuideUsesLocalizedPlainTextAndCopiesRealmlist',async({page,request,context})=>{
 test.skip(!fn,'Requires dummy Functions.');await mkdir(captures,{recursive:true});const original=await (await request.get(fn+'/bootstrap',{headers:admin})).json();
 try{
  await page.goto('/admin/login');await page.locator('[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await ready(page);await page.goto('/admin/appearance');await ready(page);
  const form=page.locator('.welcome-settings');await form.getByLabel('Kliensverzió',{exact:true}).fill('3.3.5a (12340)');await form.getByLabel('Realmlist hostnév vagy IP-cím',{exact:true}).fill('wow.example.test');await form.getByLabel('Üdvözlőüzenet',{exact:true}).fill('Szia! <b>Üdvözlünk!</b>');await form.getByRole('combobox',{name:'Üzenet nyelve',exact:true}).selectOption('en');await form.getByLabel('Üdvözlőüzenet',{exact:true}).fill('Welcome, adventurer!');await form.getByRole('button',{name:'Üdvözlőoldal mentése',exact:true}).click();await expect(page.locator('.notification')).toBeVisible();await expect(page.locator('.notification')).not.toHaveClass(/alert-error/);
  await page.reload();await ready(page);await expect(form.getByLabel('Realmlist hostnév vagy IP-cím',{exact:true})).toHaveValue('wow.example.test');
  await page.goto('/');await expect(page.locator('.welcome-message')).toHaveText('Szia! <b>Üdvözlünk!</b>');await expect(page.locator('.welcome-message b')).toHaveCount(0);await expect(page.locator('.connection-guide ol>li')).toHaveCount(3);await expect(page.locator('.realmlist-copy code')).toHaveText('set realmlist wow.example.test');await expect(page.locator('.connection-guide')).toContainText('3.3.5a (12340)');
  await context.grantPermissions(['clipboard-read','clipboard-write']);await page.bringToFront();await page.getByRole('button',{name:'Másolás',exact:true}).click();await expect(page.getByRole('status')).toHaveText('A realmlist sor a vágólapra került.');expect(await page.evaluate(()=>navigator.clipboard.readText())).toBe('set realmlist wow.example.test');
  for(const width of [390,1440]){await page.setViewportSize({width,height:1000});await fit(page);await page.screenshot({path:`${captures}/welcome-${width}.png`,fullPage:true,animations:'disabled'});}
  await page.locator('.language-picker select').selectOption('en');await expect(page.locator('html')).toHaveAttribute('lang','en');await expect(page.locator('.welcome-message')).toHaveText('Welcome, adventurer!');await expect(page.locator('.connection-guide h2')).toHaveText('Connect to the server');
 }finally{const r=await request.post(fn+'/commands',{headers:admin,data:{requestId:randomUUID(),operation:'SaveSettings',realmId:'lady',settings:original.admin.settings}});expect(r.status()).toBe(200);}
});

test('LanguageDropdownAlsoWorksOnStaticLoginAndRegistrationPages',async({page})=>{
 for(const path of ['/login','/admin/login','/register']){await page.goto(path);await page.locator('.language-picker select').selectOption('de');await expect(page.locator('html')).toHaveAttribute('lang','de');await expect(page).toHaveURL(new RegExp(path+'$'));await expect(page.locator('.language-picker button')).toHaveCount(0);await page.locator('.language-picker select').selectOption('hu');await expect(page.locator('html')).toHaveAttribute('lang','hu');}
});
