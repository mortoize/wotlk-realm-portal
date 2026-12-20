import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
import {mkdir} from 'node:fs/promises';
const fn=process.env.FUNCTIONS_URL;
const headers={'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'9001','X-Demo-Role':'admin'};
async function enable(request){test.skip(!fn,'Set FUNCTIONS_URL.');const o=await(await request.get(fn+'/lifecycle/options?realm=lady',{headers})).json();const result=await request.post(fn+'/admin/lifecycle/policy',{headers,data:{requestId:randomUUID(),policy:{...o.policy,migrationEnabled:true,accountLimit:1,maximumLevel:80}}});expect(result.status()).toBe(200);}
async function cleanup(request,name){const owner={...headers,'X-Demo-Account':'101','X-Demo-Role':'player'};const r=await request.get(fn+'/lifecycle/requests?realm=lady&status=verification-pending&search='+encodeURIComponent(name),{headers:owner});if(r.ok())for(const row of (await r.json()).rows)if(row.sourceName===name)expect((await request.post(fn+'/lifecycle/actions',{headers:owner,data:{id:row.id,action:'cancel'}})).ok()).toBe(true);}
async function login(page,admin=false){await page.goto(admin?'/admin/login':'/login');if(!admin)await page.locator('[name=account]').selectOption({label:'TESTACCOUNT'});await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}
async function ready(page){await expect(page.locator('.lifecycle-page')).toHaveAttribute('data-ready','true');await expect(page.locator('.sidebar')).toBeVisible();await expect(page.locator('footer')).toBeVisible();}
async function shot(page,name,width=1440){await ready(page);await page.setViewportSize({width,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await mkdir('.impeccable/review/lifecycle',{recursive:true});await page.screenshot({path:`.impeccable/review/lifecycle/${name}-${width}.png`,fullPage:true,animations:'disabled'});}

test('Migration saves an unverified source through Functions, reloads it and cancels it',async({page,request})=>{
 const name='Lc'+randomUUID().replace(/[^a-f]/g,'').slice(0,10);try{
 await enable(request);await login(page);await page.locator('nav a[href="/account/migration"]').click();await ready(page);await expect(page.locator('.lifecycle-readiness')).toContainText('Az előnézet használható');await expect(page.locator('.lifecycle-readiness')).toBeVisible();await shot(page,'player-empty');
 await page.getByRole('textbox',{name:'Forráskarakter neve'}).fill(name);await page.getByRole('button',{name:'Forrásadatok lekérése'}).click();await expect(page.locator('.lifecycle-details')).toContainText(name);
 await expect(page.getByRole('button',{name:'Karakter áthozása',exact:true})).toBeDisabled();await shot(page,'player-source');await shot(page,'player-source',390);
 await page.getByText('Nyilvános forrás adatai',{exact:true}).click();await expect(page.locator('.lifecycle-items a').first()).toHaveAttribute('href','/items/lady-50452');await page.locator('.lifecycle-items a').first().click();await expect(page).toHaveURL(/\/items\/lady-50452$/);await expect(page.locator('main')).toContainText("Wodin's Lucky Necklace");
 await page.goto('/account/migration');await ready(page);await page.getByRole('button',{name:'Részletek',exact:true}).first().click();await expect(page.locator('.lifecycle-details')).toContainText(name);
 await page.getByRole('button',{name:'Kérelem visszavonása',exact:true}).click();await expect(page.locator('.lifecycle-details')).toContainText('A kérelem visszavonva.');await shot(page,'player-cancelled',390);
 }finally{await cleanup(request,name);}
});

test('GM migration policy and deleted-character preview are usable without an apply step or game mutation',async({page,request})=>{
 await enable(request);await login(page,true);await page.locator('nav a[href="/admin/migrations"]').click();await ready(page);await shot(page,'admin-settings');
 const summary=page.locator('.lifecycle-page details>summary');expect(await summary.evaluate(e=>getComputedStyle(e).display)).toBe('list-item');expect(await summary.evaluate(e=>getComputedStyle(e).cursor)).toBe('pointer');await summary.focus();await page.keyboard.press('Enter');await expect(page.locator('.lifecycle-page details')).toHaveAttribute('open','');await expect(page.locator('.lifecycle-page details li').first()).toBeVisible();await shot(page,'admin-readiness-open');await shot(page,'admin-readiness-open',390);await page.keyboard.press('Enter');await expect(page.locator('.lifecycle-page details')).not.toHaveAttribute('open','');await page.setViewportSize({width:1440,height:1000});
 await page.getByLabel('Kérelmek korlátja accountonként').fill('2');await page.getByRole('button',{name:'Mentés',exact:true}).click();await expect(page.getByRole('status')).toContainText('A migrálási szabályok elmentve.');
 await page.locator('nav a[href="/admin/characters/deleted"]').click();await ready(page);await shot(page,'deleted-grid');
 await page.getByRole('searchbox',{name:'Eredeti account',exact:true}).fill('testaccount');await page.getByRole('button',{name:'Keresés',exact:true}).click();await ready(page);await expect(page.locator('.lifecycle-grid tbody tr')).toHaveCount(1);
 await page.getByRole('button',{name:'Előnézet',exact:true}).click();await expect(page.locator('.lifecycle-details')).toContainText('Oldguardian');await expect(page.getByRole('button',{name:'Karakter visszaállítása'})).toBeDisabled();await shot(page,'deleted-preview');await shot(page,'deleted-preview',390);
 await page.getByRole('searchbox',{name:'Karakter vagy GUID',exact:true}).fill('absent');await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.lifecycle-grid')).toContainText('Nincs megőrzött törölt karakter');await shot(page,'deleted-empty',390);
});

test('Lifecycle pages retain their shell in all templates and languages',async({page,request})=>{
 await enable(request);await login(page,true);await page.goto('/admin/migrations');await ready(page);
 for(const theme of ['dalaran','icecrown','chronicle']){await page.getByRole('combobox',{name:'Megjelenési sablon',exact:true}).selectOption(theme);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);await shot(page,'settings-'+theme);await shot(page,'settings-'+theme,390);}
 for(const language of ['hu','en','de','es','ru']){await page.locator('select[name=language]').selectOption(language);await expect(page.locator('html')).toHaveAttribute('lang',language);await ready(page);await shot(page,'settings-'+language,390);}
});
