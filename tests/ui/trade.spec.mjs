import {test,expect} from '@playwright/test';
async function login(page,admin=false){await page.goto(admin?'/admin/login':'/login');await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
test('Trade creates and returns an exact dummy item and retains its details',async({page})=>{
 await login(page);await page.goto('/trade');await expect(page.getByRole('button',{name:'Új hirdetés',exact:true})).toBeEnabled();await page.getByRole('button',{name:'Új hirdetés',exact:true}).click();
 await page.getByRole('combobox',{name:'Eladó karakter',exact:true}).selectOption('p1');await page.getByRole('combobox',{name:'Eladó jószág',exact:true}).selectOption('dummy-item-p1');await page.getByLabel('Csomagár SHARD-ban',{exact:true}).fill('7');
 await expect(page.locator('.trade-sell')).toContainText('Bold Cardinal Ruby');await page.getByRole('button',{name:'Letét és hirdetés jóváhagyása'}).click();await expect(page.locator('.trade-detail')).toContainText("Wodin's Lucky Necklace");await page.locator('.store-item-anchor').filter({hasText:"Wodin's Lucky Necklace"}).first().hover();await expect(page.getByRole('tooltip')).toContainText('Bold Cardinal Ruby');await page.screenshot({path:'.impeccable/review/trade-item-tooltip.png',fullPage:true,animations:'disabled'});
 await page.getByRole('button',{name:'Hirdetés visszavonása',exact:true}).click();await expect(page.locator('.trade-detail .tag')).toHaveText('Visszaadva');
 await page.getByRole('button',{name:'Saját hirdetések',exact:true}).click();await expect(page.locator('.trade-grid')).toContainText('Visszaadva');
});
test('Trade rejects online source, filters and keeps the grid bounded',async({page})=>{
 await login(page);await page.goto('/trade');await page.getByRole('button',{name:'Új hirdetés',exact:true}).click();await page.getByRole('combobox',{name:'Eladó karakter',exact:true}).selectOption('m1');
 const select=page.getByRole('combobox',{name:'Eladó jószág',exact:true});await expect(select.locator('option:not([value=""])').first()).toBeDisabled();
 await page.getByRole('button',{name:'Bezárás',exact:true}).click();await page.getByRole('combobox',{name:'Kategória',exact:true}).selectOption('gold');await expect(page.locator('.trade-grid tbody tr')).toHaveCount(1);
 await page.getByLabel('Hirdetés keresése',{exact:true}).fill('No such listing');await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.auction-empty')).toContainText('Nincs megfelelő hirdetés');
});
test('Admin Trade settings are separate and work without a page reload',async({page})=>{
 await login(page,true);await page.locator('nav a[href="/admin/trade"]').click();await expect(page.locator('main h1')).toHaveText('Trade · játékospiac');await page.getByText('Trade beállítások',{exact:true}).click();
 await expect(page.getByLabel('Vevői díj · SHARD')).toBeVisible();await page.getByRole('button',{name:'Beállítások mentése',exact:true}).click();await expect(page.getByRole('status').filter({hasText:'A Trade beállításai mentve.'})).toBeVisible();
});
test('Trade three templates fit desktop and mobile',async({page})=>{
 await login(page);await page.goto('/trade');await expect(page.locator('.trade-grid')).toBeVisible();
 for(const theme of ['dalaran','icecrown','chronicle']){
  await page.getByRole('combobox',{name:'Megjelenési sablon',exact:true}).selectOption(theme);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);
  for(const width of [1440,390]){await page.setViewportSize({width,height:1000});await expect(page.locator('.trade-grid')).toBeVisible();await expect(page.locator('.trade-tabs button').first()).toBeEnabled();if(width===390){expect(await page.locator('.trade-grid tbody tr').first().locator('.auction-price').evaluate(x=>x.getBoundingClientRect().bottom)).toBeLessThan(1000);}expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:`.impeccable/review/trade-${theme}-${width}.png`,fullPage:true,animations:'disabled'});}
 }
});

test('Gold amount validation stays responsive for an oversized value',async({page})=>{
 await login(page);await page.goto('/trade');await page.getByRole('button',{name:'Új hirdetés',exact:true}).click();await page.getByRole('combobox',{name:'Eladó karakter',exact:true}).selectOption('p1');await page.getByRole('combobox',{name:'Eladó jószág',exact:true}).selectOption('gold:p1');await page.getByLabel('Csomagár SHARD-ban',{exact:true}).fill('2');
 await page.getByLabel('Gold mennyiség',{exact:true}).fill('1000000000000000000000000000');await expect(page.getByRole('button',{name:'Letét és hirdetés jóváhagyása'})).toBeDisabled();await expect(page.locator('.error-boundary')).toHaveCount(0);
 await page.getByLabel('Gold mennyiség',{exact:true}).fill('1.2345');await expect(page.getByRole('button',{name:'Letét és hirdetés jóváhagyása'})).toBeEnabled();
});
