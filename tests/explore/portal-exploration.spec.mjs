import {test,expect} from '@playwright/test';
import {readFile} from 'node:fs/promises';
const catalogs=Object.fromEntries(await Promise.all(['hu','en','de','es','ru'].map(async code=>[code,JSON.parse(await readFile(`src/RealmPortal.Web/Localization/${code}.json`,'utf8')).text])));
const sections=[['services','Szolgáltatások'],['pricing','Árazás'],['commerce','Store, Trade és szakmák'],['payments','Fizetési módok'],['armory','Armory'],['realms','Realmek'],['rewards','Napi jutalom'],['appearance','Arculat'],['accounts','Fiókok és support'],['operations','Műveleti napló'],['characters','Karakterkezelés']];

test('ExploreAdminMenuHistoryFormsAndPublicGameTerminology',async({page},info)=>{
 const errors=[],serverErrors=[];
 page.on('pageerror',error=>errors.push(error.message));
 page.on('response',response=>{if(response.status()>=500)serverErrors.push(`${response.status()} ${new URL(response.url()).pathname}`);});
 await page.goto('/admin/login');
 if(process.env.PORTAL_EXPLORE_DUMMY==='true'){
  await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();
 }else if(process.env.PORTAL_EXPLORE_ACCOUNT&&process.env.PORTAL_EXPLORE_PASSWORD){
  await page.locator('[name=account]').fill(process.env.PORTAL_EXPLORE_ACCOUNT);await page.locator('[name=password]').fill(process.env.PORTAL_EXPLORE_PASSWORD);
  if(process.env.PORTAL_EXPLORE_TOTP)await page.locator('[name=code]').fill(process.env.PORTAL_EXPLORE_TOTP);
  await page.locator('form[action="/auth/login"] button').click();
 }else{
  if(process.env.PORTAL_EXPLORE_HEADLESS==='true')throw Error('Headless exploration needs explicit credentials or PORTAL_EXPLORE_DUMMY=true.');
  console.log('Sign in manually in the browser, then Resume in Playwright Inspector. No authentication state or trace is exported.');
  await page.pause();
 }
 await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const code=await page.locator('html').getAttribute('lang'),t=key=>catalogs[code]?.[key]??catalogs.en[key]??key;
 const marker=await page.evaluate(()=>window.__portalExplorationCircuit=crypto.randomUUID());
 async function visit(section,title,keyboard=false){
  const toggle=page.getByRole('button',{name:t('Menü'),exact:true});
  if(await toggle.isVisible()&&await toggle.getAttribute('aria-expanded')==='false')await toggle.click();
  const link=page.locator(`nav a[href="/admin/${section}"]`);
  if(keyboard){await link.focus();await link.press('Enter');}else await link.click();
  await expect(page).toHaveURL(new RegExp(`/admin/${section}$`));
  await expect(page.locator('main h1')).toHaveText(t(title));
  await expect(page.locator('.error-boundary')).toHaveCount(0);
  const actions={services:'Katalógus mentése',pricing:'Árak mentése',commerce:'Piaci szabály mentése',rewards:'Napi szabály mentése',accounts:'Megjegyzés mentése'};
  if(actions[section])await expect(page.getByRole('button',{name:t(actions[section]),exact:true})).toBeVisible();
  if(section==='commerce')await expect(page.getByRole('button',{name:t('Profession és recipe szabályok mentése'),exact:true})).toBeVisible();
  expect(await page.evaluate(()=>window.__portalExplorationCircuit)).toBe(marker);
 }
 for(const viewport of [{width:1440,height:1000},{width:390,height:844}]){
  await page.setViewportSize(viewport);
  for(const [section,title] of sections){
   await visit(section,title,section==='pricing'&&viewport.width===1440);
   expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),`document overflow: ${section}/${viewport.width}`).toBe(true);
   if(section==='payments'&&await page.locator('.provider-settings').count()){
    await page.locator('.provider-settings summary').first().click();await expect(page.locator('.provider-settings input[type=password]').first()).toHaveValue('');
   }
   await page.screenshot({path:info.outputPath(`admin-${section}-${viewport.width}.png`),fullPage:true});
  }
  await visit('pricing','Árazás');await visit('commerce','Store, Trade és szakmák');
  await page.goBack();await expect(page.locator('main h1')).toHaveText(t('Árazás'));
  await page.goForward();await expect(page.locator('main h1')).toHaveText(t('Store, Trade és szakmák'));
  expect(await page.evaluate(()=>window.__portalExplorationCircuit)).toBe(marker);
 }
 await page.setViewportSize({width:1440,height:1000});await page.goto('/armory');
 await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 await expect(page.locator('.armory-grid tbody tr').first()).toBeVisible();
 const characterLink=page.locator('.armory-grid tbody tr a').first(),characterPath=await characterLink.getAttribute('href');
 await characterLink.click();await expect(page).toHaveURL(new URL(characterPath,page.url()).href);await expect(page.locator('.character-sheet')).toBeVisible();
 const requireMedia=process.env.PORTAL_EXPLORE_REQUIRE_MEDIA==='true';
 if(requireMedia)await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});
 const item=page.locator('.item-link').first();await expect(item).toBeVisible();await item.click();await expect(page.locator('.item-detail .item-tooltip')).toBeVisible();
 if(requireMedia)await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','ready',{timeout:45000});
 const tooltip=await page.locator('.item-detail .item-tooltip').innerText();
 if(code==='hu')for(const forbidden of ['Életerő','Állóképesség','Szakértelem','Támadóerő','Felvételkor kötődik','Felszereléskor kötődik'])expect(tooltip).not.toContain(forbidden);
 await page.screenshot({path:info.outputPath('public-item.png'),fullPage:true});
 expect(errors,'browser exceptions').toEqual([]);expect(serverErrors,'HTTP server errors').toEqual([]);
});
