import {test,expect} from '@playwright/test';
import {readFile} from 'node:fs/promises';
const locales=await Promise.all(['hu','en','de','es','ru'].map(async code=>JSON.parse(await readFile(`src/RealmPortal.Web/Localization/${code}.json`,'utf8'))));
const translatedFacts={
 hu:{health:'Health',strength:'Strength',stamina:'Stamina',blue:'Blue',red:'Red',description:'Szintetikus item és statok; a megjelenési referencia külön kliens-ItemID.'},
 en:{health:'Health',strength:'Strength',stamina:'Stamina',blue:'Blue',red:'Red',description:'Synthetic item and stats; appearance reference is a separate client ItemID.'},
 de:{health:'Health',strength:'Strength',stamina:'Stamina',blue:'Blue',red:'Red',description:'Synthetisches Item und synthetische Werte; die Darstellungsreferenz ist eine separate Client-ItemID.'},
 es:{health:'Health',strength:'Strength',stamina:'Stamina',blue:'Blue',red:'Red',description:'Item y estadísticas sintéticos; la referencia de apariencia es un ItemID del cliente independiente.'},
 ru:{health:'Health',strength:'Strength',stamina:'Stamina',blue:'Blue',red:'Red',description:'Синтетический предмет и характеристики; ссылка на внешний вид — отдельный ItemID клиента.'}
};
async function ready(page){await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function language(page,code){await page.locator('select[name=language]').selectOption(code);await page.locator('.language-picker button').click();await expect(page.locator('html')).toHaveAttribute('lang',code);}

for(const locale of locales)test(`language ${locale.code} persists and preserves WoW names`,async({page})=>{
 await page.goto('/armory');await ready(page);await language(page,locale.code);await ready(page);
 await expect(page.getByRole('combobox',{name:locale.text['Kaszt'],exact:true}).locator('option[value=paladin]')).toHaveText('Paladin');
 await expect(page.getByRole('button',{name:locale.text['Ranglista'],exact:true})).toBeVisible();
 await page.reload();await expect(page.locator('html')).toHaveAttribute('lang',locale.code);await expect(page.locator('select[name=language]')).toHaveValue(locale.code);
 await page.goto('/armory/lady/p1');await expect(page.getByRole('heading',{name:'Testpal',exact:true})).toBeVisible();
 await expect(page.locator('.character-heading')).toContainText('Human · Paladin · Protection');
 await expect(page.getByRole('button',{name:locale.text['Talentek és specializációk'],exact:true})).toBeVisible();
 await page.getByRole('button',{name:locale.text['Statisztikák'],exact:true}).click();
 const facts=translatedFacts[locale.code];
 await expect(page.locator('.character-stat-groups').getByText(facts.health,{exact:true})).toBeVisible();
 await expect(page.locator('.character-stat-groups').getByText(facts.strength,{exact:true})).toBeVisible();
 await page.goto('/items/A01');await ready(page);
 await expect(page.getByRole('heading',{name:'Frostwarden Head',exact:true})).toBeVisible();
 await expect(page.locator('.item-tooltip')).toContainText('+87 '+facts.stamina);
 await expect(page.locator('.item-tooltip')).toContainText('· '+facts.blue);
 await expect(page.locator('.item-tooltip')).toContainText('· '+facts.red);
 await expect(page.locator('main')).toContainText(facts.description);
});

test('Russian Armory keeps its caption and rank heading readable on mobile',async({page})=>{
 await page.goto('/armory');await ready(page);await language(page,'ru');await ready(page);
 for(const width of [320,390]){
  await page.setViewportSize({width,height:844});
  const caption=page.locator('#armory-caption');
  await expect(caption).toHaveText('Все персонажи · общедоступная Armory');
  const before=await caption.boundingBox();
  expect(before.x).toBeGreaterThanOrEqual(0);expect(before.x+before.width).toBeLessThanOrEqual(width);
  expect(await caption.evaluate(el=>el.scrollWidth<=el.clientWidth)).toBe(true);
  const heading=page.locator('.armory-grid th').first();await expect(heading).toHaveText('Место');
  expect(await heading.evaluate(el=>{const range=document.createRange();range.selectNodeContents(el);return range.getClientRects().length;})).toBe(1);
  await page.locator('.armory-grid').evaluate(el=>el.scrollLeft=150);
  expect(await page.locator('.armory-grid').evaluate(el=>el.scrollLeft)).toBeGreaterThan(0);
  expect((await caption.boundingBox()).x).toBe(before.x);
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);
 }
});

test('Armory searches all characters, pages and ranks by selected metric',async({page})=>{
 await page.goto('/armory');await ready(page);
 await expect(page.locator('.armory-grid tbody tr')).toHaveCount(10);await expect(page.locator('.armory-pagination [role=status]')).toContainText('76 karakter');
 const first=await page.locator('.armory-grid tbody tr').first().innerText();await page.getByRole('button',{name:'Következő oldal',exact:true}).click();
 await expect(page.locator('.armory-pagination [role=status]')).toContainText('2/8');await expect(page.locator('.armory-grid tbody tr').first()).not.toHaveText(first);
 await page.getByRole('combobox',{name:'Class',exact:true}).selectOption('paladin');
 await expect(page.locator('.armory-grid table')).toHaveAttribute('aria-busy','false');await expect.poll(async()=>page.locator('.armory-grid tbody tr').count()).toBeGreaterThan(0);
 for(const row of await page.locator('.armory-grid tbody tr').all())await expect(row.locator('td').nth(3)).toContainText('Paladin');
 await page.getByRole('searchbox').fill('NoSuchCharacter123');await expect(page.getByRole('heading',{name:'Nincs megfelelő karakter'})).toBeVisible();
 await page.getByRole('button',{name:'Szűrők törlése'}).click();await page.getByRole('button',{name:'Ranglista',exact:true}).click();
 await expect(page.locator('th[aria-sort=descending]')).toContainText('iLvl');
 await expect.poll(async()=>Number(await page.locator('.armory-grid tbody tr').first().locator('td').nth(6).innerText())).toBe(258);
 await page.locator('th').getByRole('button',{name:'Achievement Points',exact:false}).click();
 await expect.poll(async()=>Number(await page.locator('.armory-grid tbody tr').first().locator('td').nth(7).innerText())).toBe(10675);
});

test('character equipment, keyboard tooltip and item details work without a media pack',async({page})=>{
 await page.route('**/media/status',route=>route.fulfill({json:{ready:false,profile:'3.3.5a'}}));
 await page.goto('/armory/lady/p1');await ready(page);
 await expect(page.locator('.equipment-slot')).toHaveCount(19);await expect(page.locator('.empty-slot')).toHaveCount(3);
 await expect(page.locator('.model-preview')).toHaveAttribute('data-model-state','missing');
 await page.locator('.viewer-settings summary').click();await expect(page.getByRole('button',{name:'Kamera visszaállítása'})).toBeDisabled();
 const link=page.getByRole('link',{name:/Frostwarden Head/});await link.focus();await expect(page.locator('.equipment-slot').first().getByRole('note')).toBeVisible();
 await link.click();await expect(page).toHaveURL(/\/items\/A01$/);await expect(page.getByRole('heading',{name:'Frostwarden Head',exact:true})).toBeVisible();
 await expect(page.locator('main')).toContainText('900001');await expect(page.locator('main')).toContainText('40571');
 await page.goto('/items/does-not-exist');await expect(page.getByRole('heading',{name:'Az item nem található'})).toBeVisible();
 await page.goto('/armory/test/p1');await expect(page.getByRole('heading',{name:'A karakter nem található'})).toBeVisible();
});

test('own character sheet and Russian mobile view retain item names',async({page})=>{
 await page.goto('/login');await page.locator('input[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await ready(page);
 await page.goto('/characters/p1');await ready(page);await expect(page.locator('.character-sheet')).toHaveCount(1);
 await language(page,'ru');await ready(page);await expect(page.locator('.character-sheet')).toHaveCount(1);
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:900});await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}
 await expect(page.getByRole('link',{name:/Frostwarden Head/})).toBeVisible();
});
