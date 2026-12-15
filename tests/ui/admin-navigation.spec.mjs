import {test,expect} from '@playwright/test';

test('AdminSettingsMenuChangesContentWithoutReloadAndSupportsHistory',async({page})=>{
 await page.goto('/admin/login');await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const marker=await page.evaluate(()=>window.__navigationTest=crypto.randomUUID());
 for(const [section,title] of [['pricing','Árazás'],['commerce','Store, Trade és szakmák'],['rewards','Napi jutalom'],['payments','Fizetési módok'],['realms','Realmek'],['services','Szolgáltatások'],['appearance','Arculat'],['accounts','Fiókok és support'],['pricing','Árazás']]){
  await page.locator(`nav a[href="/admin/${section}"]`).click();await expect(page.locator('main h1')).toHaveText(title);expect(await page.evaluate(()=>window.__navigationTest)).toBe(marker);await expect(page.locator('.error-boundary')).toHaveCount(0);
 }
 await expect(page.getByRole('button',{name:'Árak mentése',exact:true})).toBeVisible();
 await page.goBack();await expect(page.locator('main h1')).toHaveText('Fiókok és support');
 await page.goForward();await expect(page.getByRole('button',{name:'Árak mentése',exact:true})).toBeVisible();
 expect(await page.evaluate(()=>window.__navigationTest)).toBe(marker);
});

test('HungarianItemAndCharacterDataPreserveCanonicalWowTerms',async({page})=>{
 await page.goto('/armory/lady/p1');await expect(page.locator('.stat-grid').getByText('Strength',{exact:true})).toBeVisible();await expect(page.locator('.stat-grid')).not.toContainText('Erő');
 await expect(page.locator('.equipment-slot').first()).toContainText('Head');
 await page.goto('/items/A01');const tooltip=page.locator('.item-tooltip');await expect(tooltip).toContainText('Binds when equipped');await expect(tooltip).toContainText('+87 Stamina');await expect(tooltip).toContainText('Blue');await expect(tooltip).toContainText('Red');
 for(const forbidden of ['Életerő','Állóképesség','Szakértelem','Felvételkor kötődik','Felszereléskor kötődik'])await expect(tooltip).not.toContainText(forbidden);
});
