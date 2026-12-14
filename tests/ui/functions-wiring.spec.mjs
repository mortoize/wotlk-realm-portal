import {test,expect} from '@playwright/test';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {createServer} from 'node:net';

test('public status and admin previews use the Functions backend',async({page,request})=>{
 const ready=await request.get('/health/ready');expect(ready.status()).toBe(200);expect(await ready.json()).toMatchObject({backend:'RealmPortal.Functions',mode:'dummy',nativeConnections:false});
 await page.goto('/status');await expect(page.locator('tbody tr')).toHaveCount(2);await expect(page.locator('tbody')).toContainText('Lady Vajs’ir');await expect(page.locator('tbody')).not.toContainText('RealmPortal.Functions');
 await page.getByRole('button',{name:'Újrapróbálás'}).click();await expect(page.locator('tbody tr')).toHaveCount(2);
 await page.goto('/admin/login');await page.locator('input[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
 await page.goto('/admin/realms');await expect(page.getByRole('heading',{name:'Realmek',exact:true,level:1})).toBeVisible();
 await page.getByRole('button',{name:'Dummy kapcsolatpróba'}).click();await expect(page.locator('.notice')).toContainText('A Functions ellenőrizte a realm-minta formátumát.');
 await page.goto('/admin/accounts');await page.locator('textarea').fill('Browser → Functions support proof');await page.getByRole('button',{name:'Megjegyzés mentése'}).click();
 await expect(page.getByRole('status')).toContainText('a Functions naplójába került');
 await page.goto('/admin/operations');await expect(page.locator('main')).toContainText('Browser → Functions support proof');
 await page.screenshot({path:'artifacts/functions-wiring-admin.png',fullPage:true});
});

test.describe('unavailable Functions',()=>{
 let processHandle,base;
 test.beforeAll(async({request})=>{
  const listener=createServer();await new Promise(r=>listener.listen(0,'127.0.0.1',r));const port=listener.address().port;await new Promise(r=>listener.close(r));base=`http://127.0.0.1:${port}`;
  processHandle=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll')],{cwd:resolve('src/RealmPortal.Web'),env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',ASPNETCORE_URLS:base,Backend__Mode:'Http',Backend__BaseUrl:'http://127.0.0.1:1/api/'},stdio:'ignore'});
  await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);
 });
 test.afterAll(()=>{processHandle?.kill();});
 test('missing Functions shows an error and never creates a local dummy session',async({page,request,context})=>{
  await page.setViewportSize({width:390,height:844});
  expect((await request.get(base+'/health/ready')).status()).toBe(503);
  await page.goto(base+'/status');await expect(page.getByRole('alert')).toHaveText('A dummy Functions nem érhető el. Próbáld újra később.');await expect(page.locator('tbody tr')).toHaveCount(0);
  await page.getByRole('button',{name:'Újrapróbálás'}).click();await expect(page.getByRole('alert')).toBeVisible();
  await page.screenshot({path:'artifacts/functions-unavailable-mobile.png',fullPage:true});
  for(const route of ['/login','/admin/login']){
   await page.goto(base+route);await page.locator('input[name=code]').fill('123456');await page.getByRole('button',{name:'Belépés a mintafelületre'}).click();
   await expect(page).toHaveURL(new RegExp(route+'\\?error=backend$'));await expect(page.getByRole('alert')).toContainText('A dummy Functions nem érhető el.');
   expect((await context.cookies(base)).filter(c=>['rp.player','rp.admin'].includes(c.name))).toHaveLength(0);
  }
 });
});
