import {test,expect} from '@playwright/test';
import {mkdir} from 'node:fs/promises';
const root=process.env.FUNCTIONS_URL;
const h={'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':'101','X-Demo-Role':'player'};
async function login(page,account='TESTACCOUNT'){await page.goto('/login');await page.locator('[name=account]').selectOption({label:account});await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();await page.goto('/account/game-accounts');await ready(page);}
async function ready(page){await expect(page.locator('.movements-page')).toHaveAttribute('data-ready','true');await expect(page.locator('footer')).toBeVisible();}
async function shot(page,name,width=1440){await ready(page);await page.setViewportSize({width,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);expect(await page.locator('main').evaluate(e=>e.scrollLeft)).toBe(0);await mkdir('.impeccable/review/movements',{recursive:true});await page.screenshot({path:`.impeccable/review/movements/${name}-${width}.png`,fullPage:true,animations:'disabled'});}
async function clean(request,id){if(!id||!root)return;const r=await request.get(root+'/account-movements/detail?id='+id,{headers:h});if(r.ok()){const row=await r.json();if(!['cancelled','completed','expired'].includes(row.status))expect((await request.post(root+'/account-movements/actions',{headers:h,data:{id,revision:row.revision,action:'cancel'}})).ok()).toBe(true);}}

test('Private invitation and both approvals work without reload and fit all templates and languages',async({page,browser,request,baseURL})=>{
 test.skip(!root,'Set FUNCTIONS_URL to an isolated Dummy host.');const runtime=await(await request.get(root+'/runtime',{headers:h})).json();expect(runtime.mode.toLowerCase()).toBe('dummy');
 const receiver=await browser.newContext({baseURL});const target=await receiver.newPage();let id;
 try{
  await login(page);const source=page.locator('.movements-page');if(await source.getByText('Még nincs kérelmed. Indíts új átadást, vagy csatlakozz egy meghívási kóddal.',{exact:true}).isVisible())await shot(page,'empty',390);await source.getByRole('button',{name:'Meghívás létrehozása'}).click();await expect(page.locator('.movement-invitation textarea')).toBeVisible();const invitation=await page.locator('.movement-invitation textarea').inputValue();expect(invitation).toHaveLength(64);await shot(page,'invitation',390);
  const rows=await(await request.get(root+'/account-movements',{headers:h})).json();id=rows.rows[0].id;
  await login(target,'FAMILYTEST');await target.locator('.movements-page').getByRole('button',{name:'Meghívás elfogadása'}).click();await target.getByLabel('Meghívási kód',{exact:true}).fill(invitation);await expect(target.getByRole('button',{name:'Csatlakozás a kérelemhez'})).toBeEnabled();await target.getByRole('button',{name:'Csatlakozás a kérelemhez'}).click();await expect(target.locator('.movement-detail')).toContainText('TESTACCOUNT');
  await source.getByRole('button',{name:'Adatok frissítése',exact:true}).click();await ready(page);await page.getByRole('button',{name:'Előnézet frissítése',exact:true}).click();await expect(page.locator('.movement-proof')).toBeVisible();
  await page.getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('WrongPass123!');await page.getByRole('button',{name:'Ezt az előnézetet jóváhagyom'}).click();await expect(source.getByRole('alert')).toContainText('Érvénytelen');await expect(page.locator('.portal')).toBeVisible();await shot(page,'proof-error',390);
  await page.getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('DemoPass123!');await page.getByRole('button',{name:'Ezt az előnézetet jóváhagyom'}).click();await expect(page.locator('.movement-parties')).toContainText('Jóváhagyva');await expect(page.locator('.movement-parties')).toContainText('Jóváhagyásra vár');
  await target.locator('.movements-page').getByRole('button',{name:'Adatok frissítése',exact:true}).click();await ready(target);await target.getByLabel('Jelenlegi WotLK-jelszó',{exact:true}).fill('DemoPass123!');await target.getByRole('button',{name:'Ezt az előnézetet jóváhagyom'}).click();await expect(target.locator('.movement-detail')).toContainText('Mindkét account jóváhagyta ezt az előnézetet.');await expect(target.getByRole('button',{name:'Jóváhagyott művelet végrehajtása'})).toBeEnabled();await shot(target,'both-approved');
  for(const theme of ['dalaran','icecrown','chronicle']){await page.getByRole('combobox',{name:'Megjelenési sablon',exact:true}).selectOption(theme);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);for(const width of [1440,390])await shot(page,'source-'+theme,width);}
  for(const language of ['en','de','es','ru']){await page.locator('select[name=language]').selectOption(language);await expect(page.locator('html')).toHaveAttribute('lang',language);await ready(page);await page.locator(`[data-request-id="${id}"] button`).click();await expect(page.locator('.movement-detail')).toBeVisible();await shot(page,'source-'+language,390);}
 }finally{await clean(request,id);await receiver.close();}
});

test('Merge explains an online-character blocker and still permits cancellation',async({page,request})=>{
 test.skip(!root,'Set FUNCTIONS_URL to an isolated Dummy host.');const runtime=await(await request.get(root+'/runtime',{headers:h})).json();expect(runtime.mode.toLowerCase()).toBe('dummy');let id;
 try{
  const invite=await(await request.post(root+'/account-movements/create',{headers:h,data:{requestId:crypto.randomUUID(),kind:'merge',realm:'',characterId:null}})).json();id=invite.id;
  const joined=await(await request.post(root+'/account-movements/join',{headers:{...h,'X-Demo-Account':'102'},data:{invitation:invite.invitation}})).json();
  expect((await request.post(root+'/account-movements/actions',{headers:h,data:{id,revision:joined.revision,action:'preview'}})).ok()).toBe(true);
  await login(page);await page.locator(`[data-request-id="${id}"] button`).click();await expect(page.locator('.movement-detail')).toContainText('Az érintett karaktereknek ki kell lépniük a világból.');await expect(page.getByRole('button',{name:'Ezt az előnézetet jóváhagyom'})).toHaveCount(0);await expect(page.getByRole('button',{name:'Kérelem visszavonása'})).toBeEnabled();await shot(page,'merge-blocked',390);
 }finally{await clean(request,id);}
});
