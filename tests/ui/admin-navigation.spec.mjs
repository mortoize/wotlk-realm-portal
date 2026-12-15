import {test,expect} from '@playwright/test';

test('AdminSettingsMenuChangesContentWithoutReloadAndSupportsHistory',async({page})=>{
 await page.goto('/admin/login');await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 const marker=await page.evaluate(()=>window.__navigationTest=crypto.randomUUID());
 for(const [section,title] of [['pricing','Árazás'],['commerce','Store, Trade és szakmák'],['rewards','Napi jutalom'],['payments','Fizetési módok'],['armory','Armory'],['realms','Realmek'],['services','Szolgáltatások'],['appearance','Arculat'],['accounts','Fiókok és support'],['pricing','Árazás']]){
  await page.locator(`nav a[href="/admin/${section}"]`).click();await expect(page.locator('main h1')).toHaveText(title);expect(await page.evaluate(()=>window.__navigationTest)).toBe(marker);await expect(page.locator('.error-boundary')).toHaveCount(0);
 }
 await expect(page.getByRole('button',{name:'Árak mentése',exact:true})).toBeVisible();
 await page.goBack();await expect(page.locator('main h1')).toHaveText('Fiókok és support');
 await page.goForward();await expect(page.getByRole('button',{name:'Árak mentése',exact:true})).toBeVisible();
 expect(await page.evaluate(()=>window.__navigationTest)).toBe(marker);
});

test('HungarianItemAndCharacterDataPreserveCanonicalWowTerms',async({page})=>{
 await page.goto('/armory');await expect(page.locator('.armory-grid th').filter({hasText:'Achievement Points'})).toBeVisible();
 await page.goto('/armory/lady/p1');await page.getByRole('button',{name:'Stats',exact:true}).click();await expect(page.locator('.character-stat-groups').getByText('Strength',{exact:true})).toBeVisible();await expect(page.locator('.character-stat-groups')).not.toContainText('Erő');
 await page.getByRole('button',{name:'Equipment',exact:true}).click();await expect(page.locator('.equipment-slot').first()).toContainText('Head');
 await page.goto('/items/A01');const tooltip=page.locator('.item-tooltip');await expect(tooltip).toContainText('Item Level: 213');await expect(tooltip).toContainText('Requires Level: 80');await expect(tooltip).toContainText('Binds when equipped');await expect(tooltip).toContainText('+87 Stamina');await expect(tooltip).toContainText('Blue');await expect(tooltip).toContainText('Red');
 for(const forbidden of ['Életerő','Állóképesség','Szakértelem','Felvételkor kötődik','Felszereléskor kötődik'])await expect(tooltip).not.toContainText(forbidden);
});


test('AdminSettingsSequentialSavesKeepOtherGroupsAndRefreshTheSnapshot',async({page})=>{
 await page.goto('/admin/login');await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 await page.locator('nav a[href="/admin/commerce"]').click();
 const pets=page.getByLabel('Pets',{exact:true}),skill=page.getByRole('combobox',{name:'Cél profession skill',exact:true});
 const originalPets=await pets.isChecked(),originalSkill=await skill.inputValue(),nextSkill=originalSkill==='375'?'450':'375';
 const saved=()=>expect(page.getByRole('status')).toContainText('Dummy adminbeállítások mentve.');
 try{
  await pets.setChecked(!originalPets);await page.getByRole('button',{name:'Piaci szabály mentése',exact:true}).click();await saved();
  await skill.selectOption(nextSkill);await page.getByRole('button',{name:'Profession és recipe szabályok mentése',exact:true}).click();await saved();
  await page.reload();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await expect(pets).toBeChecked({checked:!originalPets});await expect(skill).toHaveValue(nextSkill);
  await skill.selectOption('300');await page.getByRole('button',{name:'Profession és recipe szabályok mentése',exact:true}).click();await saved();
  await page.reload();await expect(skill).toHaveValue('300');await expect(pets).toBeChecked({checked:!originalPets});
 }finally{
  await page.goto('/admin/commerce');await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await pets.setChecked(originalPets);await page.getByRole('button',{name:'Piaci szabály mentése',exact:true}).click();await saved();
  await page.reload();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await skill.selectOption(originalSkill);await page.getByRole('button',{name:'Profession és recipe szabályok mentése',exact:true}).click();await saved();
 }
});
