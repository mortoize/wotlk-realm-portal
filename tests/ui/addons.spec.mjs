import {test,expect} from '@playwright/test';
import {createServer,request as forward} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {mkdir} from 'node:fs/promises';
test.setTimeout(90000);
const fn=process.env.FUNCTIONS_URL||'http://127.0.0.1:17811/api/v1';
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const captures='.impeccable/review';
const source={id:'0123456789abcdef0123456789abcdef',repository:'GuildDKP-WOTLK',name:'ElvUI_GuildDKP',description:'Original WoW 3.3.5a / Interface 30300: GuildDKP-WOTLK maintained source, CI and versioned packages.',category:'Raid',assetPattern:'GuildDKP-WOTLK-*.zip',enabled:true,sortOrder:0};
const release=channel=>({channel,version:channel==='rc'?'v0.16.7-RC1':'v0.16.1',releaseUrl:'https://github.com/mortoize/GuildDKP-WOTLK/releases/tag/'+(channel==='rc'?'v0.16.7-RC1':'v0.16.1'),publishedAt:'2026-12-17T07:22:31Z',assetName:'GuildDKP-WOTLK-0.16.7-RC1.zip',bytes:250000,digest:null,available:true,packageStatus:'available'});
async function fixture(request,run){
 expect(['127.0.0.1','localhost']).toContain(new URL(fn).hostname);
 expect((await(await request.get(fn+'/runtime',{headers:{'X-Portal-Service-Key':key}})).json()).mode).toBe('dummy');
 const state={fail:false,delay:0,empty:false,long:false,missing:false,adminFail:false,duplicate:false,revision:1,source:{...source},commands:[]};
 const proxy=createServer(async(req,res)=>{
  const url=new URL(req.url,'http://fixture');let body='';for await(const chunk of req)body+=chunk;
  const json=(value,status=200)=>{res.writeHead(status,{'content-type':'application/json'});res.end(JSON.stringify(value));};
  if(url.pathname==='/api/v1/addons'){
   if(state.delay)await new Promise(r=>setTimeout(r,state.delay));if(state.fail)return json({error:'Injected isolated outage'},503);
   const search=url.searchParams.get('search')||'';const empty=state.empty||search.includes('absent');
   return json({rows:empty?[]:[{...state.source,name:state.long?'ExtremelyLongAddonNameWithoutBreaks'.repeat(4):state.source.name,repositoryUrl:'https://github.com/mortoize/GuildDKP-WOTLK',stable:release('stable'),rc:{...release('rc'),available:!state.missing},checkedAt:'2026-12-20T08:00:00Z'}],total:empty?0:1,page:1,pages:1,checkedAt:null});
  }
  if(url.pathname==='/api/v1/admin/addons'){
   if(req.method==='GET'&&state.adminFail)return json({error:'Injected admin read outage'},503);
   if(req.method==='POST'&&state.duplicate)return json({error:'Ez a repository már szerepel a listában.'},409);
   if(req.method==='POST'){const command=JSON.parse(body);state.commands.push(command);state.revision++;if(command.action==='save')state.source=command.source;}
   return json({revision:state.revision,refreshHours:6,owner:'mortoize',tokenConfigured:false,retryAt:null,sources:[{source:state.source,status:'public',message:'',checkedAt:'2026-12-20T08:00:00Z',nextCheck:null,stable:'v0.16.1',rc:'v0.16.7-RC1'}]});
  }
  if(url.pathname.startsWith('/api/v1/addons/download/'))return json({error:'Injected unavailable package'},404);
  const upstream=forward(new URL(req.url,new URL(fn).origin),{method:req.method,headers:req.headers},reply=>{res.writeHead(reply.statusCode,reply.headers);reply.pipe(res);});upstream.on('error',()=>{if(!res.headersSent)res.writeHead(503);res.end();});upstream.end(body);
 });
 await new Promise(r=>proxy.listen(0,'127.0.0.1',r));const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base=`http://127.0.0.1:${probe.address().port}`;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:`http://127.0.0.1:${proxy.address().port}/api/`},stdio:['ignore','pipe','pipe']});let diagnostics='';for(const stream of [web.stdout,web.stderr])stream.on('data',x=>diagnostics=(diagnostics+x).slice(-6000));
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await mkdir(captures,{recursive:true});await run({base,state});}catch(e){console.log(diagnostics);throw e;}finally{web.kill();proxy.closeAllConnections();await new Promise(r=>proxy.close(r));}
}
async function shot(page,name,width=390){if(name!=='loading'&&await page.locator('.addon-directory').count())await expect(page.locator('.addon-directory')).toHaveAttribute('data-ready','true');await page.setViewportSize({width,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);await page.screenshot({path:`${captures}/addons-${name}-${width}.png`,fullPage:true,animations:'disabled'});}
async function login(page,base,admin=false){await page.goto(base+(admin?'/admin/login':'/login'));if(!admin)await page.locator('[name=account]').selectOption({label:'TESTACCOUNT'});await page.locator('[name=code]').fill('123456');await page.locator('form[action="/auth/demo-login"] button').click();await expect(page.locator('.portal[data-ready=true]')).toBeVisible();}

test('Public addons expose releases without login, guide, filters and safe download failure',async({page,request})=>fixture(request,async({base,state})=>{
 await page.goto(base+'/addons');await expect(page.locator('.addon-row')).toHaveCount(1);await expect(page.locator('.download')).toHaveCount(2);await shot(page,'public',1440);await shot(page,'public');
 await page.locator('.addon-guide summary').click();await expect(page.locator('.addon-guide ol')).toBeVisible();await shot(page,'guide');
 await page.getByRole('combobox',{name:'Kiadási csatorna'}).selectOption('rc');await expect(page.locator('.download')).toHaveCount(1);
 await page.locator('.download').click();await expect(page).toHaveURL(/download=unavailable/);await expect(page.getByRole('alert')).toContainText('A csomag most nem tölthető le');await page.getByRole('combobox',{name:'Kiadási csatorna'}).selectOption('rc');await expect(page.locator('.download')).toHaveCount(1);await page.getByRole('combobox',{name:'Kiadási csatorna'}).selectOption('all');await expect(page.locator('.download')).toHaveCount(2);await expect(page.locator('.addon-directory')).toHaveAttribute('aria-busy','false');await shot(page,'download-error');
 state.long=true;state.missing=true;await page.reload();await expect(page.locator('.package-note')).toBeVisible();await shot(page,'long');
}));
test('Public addons handle loading, outage, recovery and empty search without stale rows',async({page,request})=>fixture(request,async({base,state})=>{
 await page.goto(base+'/addons');await expect(page.locator('.addon-row')).toHaveCount(1);state.delay=2000;await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.addon-row')).toHaveCount(0);await expect(page.getByRole('button',{name:'Keresés',exact:true})).toBeDisabled();await shot(page,'loading');await expect(page.locator('.addon-row')).toHaveCount(1);
 state.delay=0;state.fail=true;await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.getByRole('alert')).toContainText('Az addonlista most nem tölthető be');await shot(page,'error');state.fail=false;await page.getByRole('button',{name:'Újrapróbálás'}).click();await expect(page.locator('.addon-row')).toHaveCount(1);
 await page.getByRole('searchbox').fill('absent');await page.getByRole('button',{name:'Keresés',exact:true}).click();await expect(page.locator('.addon-empty')).toBeVisible();await shot(page,'empty');
}));
test('Addon listing preserves player shell, three themes and five languages',async({page,request})=>fixture(request,async({base})=>{
 await login(page,base);await page.goto(base+'/addons');await expect(page.locator('.sidebar')).toBeVisible();await expect(page.locator('.addon-row')).toHaveCount(1);
 for(const theme of ['dalaran','icecrown','chronicle']){await page.locator('select').filter({has:page.locator('option[value="icecrown"]')}).selectOption(theme);await expect(page.locator('.portal')).toHaveAttribute('data-template',theme);await shot(page,'player-'+theme,1440);await shot(page,'player-'+theme);}
 for(const lang of ['hu','en','de','es','ru']){await page.locator('select[name=language]').selectOption(lang);await expect(page.locator('html')).toHaveAttribute('lang',lang);await expect(page.locator('.addon-row')).toHaveCount(1);await shot(page,'lang-'+lang);}
}));
test('Admin addon source can be edited and refresh scheduled; player cannot enter admin',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base,true);await page.goto(base+'/admin/addons');await expect(page.locator('.addon-sources li')).toHaveCount(1);await shot(page,'admin',1440);await shot(page,'admin');
 await page.getByRole('button',{name:'Szerkesztés',exact:true}).click();await page.getByRole('textbox',{name:'Megjelenített név',exact:true}).fill('Changed addon');await shot(page,'admin-edit');await page.locator('.addon-source-form').getByRole('button',{name:'Mentés',exact:true}).click();await expect(page.getByRole('status')).toContainText('Az addonbeállítások elmentve');expect(state.source.name).toBe('Changed addon');
 await page.getByRole('button',{name:'Frissítés ütemezése'}).click();await expect(page.getByRole('status')).toContainText('A frissítés ütemezve');expect(state.commands.at(-1).action).toBe('refresh');
 await page.context().clearCookies();await login(page,base);await page.goto(base+'/admin/addons');await expect(page.locator('.addon-sources')).toHaveCount(0);
}));

 test('Admin addon recovery clears resolved alerts and explains duplicate repositories',async({page,request})=>fixture(request,async({base,state})=>{
 await login(page,base,true);state.adminFail=true;await page.goto(base+'/admin/addons');await expect(page.getByRole('alert')).toContainText('Az addonbeállítások nem tölthetők be');await shot(page,'admin-load-error');
 state.adminFail=false;await page.getByRole('button',{name:'Újrapróbálás',exact:true}).click();await expect(page.locator('.addon-sources li')).toHaveCount(1);await expect(page.getByRole('alert')).toHaveCount(0);await shot(page,'admin-recovered');
 await page.getByRole('button',{name:'Szerkesztés',exact:true}).click();state.duplicate=true;await page.locator('.addon-source-form').getByRole('button',{name:'Mentés',exact:true}).click();await expect(page.getByRole('alert')).toContainText('Szerkeszd a meglévő forrást');await expect(page.getByRole('alert')).not.toContainText('Frissítsd az oldalt');await expect(page.locator('.addon-source-form')).toBeVisible();await shot(page,'admin-conflict');
 state.duplicate=false;await page.getByRole('textbox',{name:'Repository neve',exact:true}).fill('Different-WOTLK');await page.locator('.addon-source-form').getByRole('button',{name:'Mentés',exact:true}).click();await expect(page.getByRole('status')).toContainText('Az addonbeállítások elmentve');await expect(page.getByRole('alert')).toHaveCount(0);
}));
