import {test,expect} from '@playwright/test';
import {createServer} from 'node:http';
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {mkdir} from 'node:fs/promises';

const functions=process.env.FUNCTIONS_URL||'http://127.0.0.1:17911/api/v1';
const serviceKey=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const captures='.impeccable/review/professions';
const definitions=[
 {skillId:202,key:'engineering',name:'Engineering',primary:true,minimumLevel:65,trainerEntries:173,allEntries:290,specializations:['gnomish','goblin']},
 {skillId:171,key:'alchemy',name:'Alchemy',primary:true,minimumLevel:65,trainerEntries:91,allEntries:247,specializations:['potion','elixir','transmutation']},
 {skillId:129,key:'first-aid',name:'First Aid',primary:false,minimumLevel:35,trainerEntries:13,allEntries:16,specializations:[]}
];
async function fixture(request,admin,run){
 const seedResponse=await request.get(functions+'/bootstrap',{headers:{'X-Portal-Service-Key':serviceKey,'X-Demo-Account':admin?'9001':'101','X-Demo-Role':admin?'admin':'player'}});expect(seedResponse.status()).toBe(200);
 const seed=await seedResponse.json(),actor=seed.account;
 const state={online:true,quotes:[],commands:[],orders:[],quoteId:0,delay:false,release:()=>{},noChanges:false,failCatalog:false,settings:structuredClone(seed.admin?.settings)};
 const character={...(seed.characters[0]??seed.admin.characters[0]),id:'fixture-engineer',name:'FixtureEngineer',accountId:actor.accountId,realmId:'lady',level:80,revision:1,isBot:false,pendingServiceFlags:0,
  professions:[{key:'engineering',name:'Engineering',rank:375,maxRank:450,knownRecipes:10,secondary:false},{key:'alchemy',name:'Alchemy',rank:450,maxRank:450,knownRecipes:20,secondary:false}]};
 const runtime={...seed.runtime,mode:'native',nativeConnections:true,administrationEnabled:true,registrationEnabled:false,realms:seed.realms,portalTitle:'RealmPortal integration fixture'};
 const catalog=()=>({realmId:'lady',ready:true,reason:'',professions:definitions,recipeModes:['trainer','all'],defaultRecipeMode:'all'});
 const snapshot=()=>({...seed,account:actor,runtime,characters:[{...character,online:state.online}],orders:state.orders,wallet:{total:'1000',held:state.orders.some(o=>o.status==='queued')?'7':'0',available:'993'},
  admin:admin?{...seed.admin,settings:state.settings,characters:[{...character,online:state.online}]}:undefined});
 const backend=createServer(async(req,res)=>{
  let text='';for await(const chunk of req)text+=chunk;
  const url=new URL(req.url,'http://fixture'),path=url.pathname;res.setHeader('content-type','application/json');const reply=x=>res.end(JSON.stringify(x));
  if(path.endsWith('/runtime'))return reply(runtime);
  if(path.endsWith('/auth/login')||path.endsWith('/auth/demo-login'))return reply({account:actor,sessionToken:'isolated-profession-contract'});
  if(path.endsWith('/auth/session'))return reply(actor);
  if(path.endsWith('/bootstrap'))return reply(snapshot());
  if(path.endsWith('/profile'))return reply({displayName:actor.name,language:'hu',avatar:'',bio:'',revision:1});
  if(path.endsWith('/security'))return reply({totpEnabled:true,totpRequired:false,enrollmentOnly:false,recoveryCodesRemaining:8,email:'',emailVerified:false,policy:{adminTotpRequired:false,playerTotpRequired:false,emailRequired:false},emailVerificationAvailable:false});
  if(path.endsWith('/characters'))return reply([{...character,online:state.online}]);
  if(path.endsWith('/services/professions/admin'))return reply({catalog:catalog(),apiVersion:1,moduleVersion:'0.1.0-RC1',catalogRevision:'b'.repeat(64),enabled:true,databaseReady:true,catalogReady:true});
  if(path.endsWith('/services')){
   if(state.failCatalog){res.statusCode=503;return reply({error:'Controlled catalog outage.'});}
   return reply({realmId:'lady',services:['ff','profession','recipes'].map(kind=>({kind,available:true,reason:''})),professions:catalog()});
  }
  if(path.endsWith('/services/reservations'))return reply({realmId:'lady',jobs:[],hasMore:false,nextBefore:null});
  if(path.endsWith('/quotes')){
   const body=JSON.parse(text);state.quotes.push(body);
   if(state.delay&&body.profession?.specialization==='gnomish')await new Promise(r=>state.release=r);
   if(state.noChanges){res.statusCode=409;return reply({error:'A karakter már rendelkezik a kiválasztott csomag tartalmával.'});}
   const profile=body.profession,detail=profile?{profession:profile.key==='alchemy'?'Alchemy':'Engineering',beforeSkill:375,afterSkill:450,afterMax:450,recipeMode:profile.recipes,specialization:profile.specialization,
    newRecipes:137,additions:Array.from({length:137},(_,i)=>({spellId:10000+i,name:'Fixture recipe '+String(i+1).padStart(3,'0'),reason:''})),excluded:[{spellId:9999,name:'Other specialization recipe',reason:'specialization'}]}:null;
   return reply({id:'profession-quote-'+(++state.quoteId),kind:body.kind,name:profile?'Profession boost':'FastForward',realmId:'lady',characterId:character.id,target:character.name,revision:1,
    price:admin?'0':'7',expiresAt:new Date(Date.now()+300000).toISOString(),details:['A profession szolgáltatás a következő normál játékosbelépéskor teljesül.'],request:body,profession:detail});
  }
  if(path.endsWith('/commands')){
   const body=JSON.parse(text);state.commands.push(body);if(body.settings)state.settings=body.settings;
   else if(body.quoteId)state.orders=[{id:'order-one',name:'Profession boost',target:character.name,realmId:'lady',price:admin?'0':'7',status:'queued',quoteId:body.quoteId,createdAt:new Date().toISOString(),note:'A profession szolgáltatás a következő normál játékosbelépésre vár.',canCancel:true}];
   return reply({message:'Fixture operation accepted.',snapshot:snapshot()});
  }
  res.statusCode=404;reply({error:'Unexpected fixture route: '+path});
 });
 await new Promise(r=>backend.listen(0,'127.0.0.1',r));const probe=createServer();await new Promise(r=>probe.listen(0,'127.0.0.1',r));const base='http://127.0.0.1:'+probe.address().port;await new Promise(r=>probe.close(r));
 const web=spawn('dotnet',[resolve('src/RealmPortal.Web/bin/Release/net10.0/RealmPortal.Web.dll'),'--urls',base],{cwd:resolve('src/RealmPortal.Web'),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',Backend__Mode:'Http',Backend__BaseUrl:'http://127.0.0.1:'+backend.address().port+'/api/'},stdio:'ignore'});
 try{await expect.poll(async()=>{try{return(await request.get(base+'/health',{timeout:1000})).status();}catch{return 0;}},{timeout:20000}).toBe(200);await run({base,state,character});}
 finally{state.release();web.kill();backend.closeAllConnections();await new Promise(r=>backend.close(r));}
}
async function login(page,base,admin=false){
 await page.goto(base+(admin?'/admin/login':'/login'));await page.locator('[name=account]').fill(admin?'SERVERADMIN':'TESTACCOUNT');
 await page.locator('[name=password]').fill('FixturePass1!');await page.locator('form[action="/auth/login"] button').click();
 await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
}
async function fit(page){expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBe(true);}

test('OnlineProfessionUsesFixed450AutomaticPriceAndBoundedRecipeDetailsAcrossThemes',async({page,request})=>fixture(request,false,async({base,state})=>{
 const errors=[];page.on('pageerror',e=>errors.push(e.message));await login(page,base);await page.goto(base+'/shop');
 await page.getByRole('combobox',{name:'Szolgáltatás',exact:true}).selectOption('profession');await expect(page.locator('#quote-panel')).toBeVisible();
 const form=page.locator('.profession-form');await expect(form.getByRole('textbox',{name:'Cél skill',exact:true})).toHaveValue('450 / 450 · Grand Master');
 await expect(form.locator('option[value="375"]')).toHaveCount(0);await expect(page.getByRole('button',{name:'Tételes ajánlat kérése',exact:true})).toHaveCount(0);
 await form.getByRole('combobox',{name:'Specialization',exact:true}).selectOption('gnomish');
 await expect(page.locator('.profession-summary')).toContainText('gnomish');expect(state.quotes.at(-1).profession).toMatchObject({key:'engineering',rank:450,recipes:'all',specialization:'gnomish'});
 await page.locator('.profession-recipes summary').click();await expect(page.locator('.profession-recipes li')).toHaveCount(20);
 await page.locator('.recipe-pages').getByRole('button',{name:'Következő',exact:true}).click();await expect(page.locator('.profession-recipes li').first()).toHaveText('Fixture recipe 021');
 await mkdir(captures,{recursive:true});
 for(const theme of ['dalaran','icecrown','chronicle']){
  await page.locator('.header-appearance select').selectOption(theme);
  for(const width of [1440,390]){await page.setViewportSize({width,height:900});await fit(page);await page.screenshot({path:captures+'/player-'+theme+'-'+width+'.png',fullPage:true,animations:'disabled'});}
 }
 await page.setViewportSize({width:1440,height:1000});await page.getByRole('button',{name:/^Megerősítés ·/}).click();await expect(page).toHaveURL(/\/orders$/);
 await expect(page.locator('.order')).toContainText('FixtureEngineer');await expect(page.getByRole('button',{name:'Rendelés visszavonása',exact:true})).toBeVisible();expect(state.commands).toHaveLength(1);expect(errors).toEqual([]);
}));

test('RapidSpecializationChangesDiscardStaleQuoteAndRecipesRequireExisting450',async({page,request})=>fixture(request,false,async({base,state})=>{
 await login(page,base);await page.goto(base+'/shop');const kind=page.getByRole('combobox',{name:'Szolgáltatás',exact:true});await kind.selectOption('profession');
 await expect(page.locator('#quote-panel')).toBeVisible();state.delay=true;
 const specialization=page.locator('.profession-form').getByRole('combobox',{name:'Specialization',exact:true});await specialization.selectOption('gnomish');
 await expect.poll(()=>state.quotes.some(q=>q.profession?.specialization==='gnomish')).toBe(true);
 await specialization.selectOption('goblin');await expect(page.locator('.profession-summary')).toContainText('goblin');const current=state.quoteId;state.release();
 await expect(page.locator('.profession-summary')).toContainText('goblin');
 await kind.selectOption('recipes');await expect(page.locator('.profession-form').getByRole('combobox',{name:'Profession',exact:true})).toHaveValue('alchemy');
 await expect(page.locator('.profession-form option[value="engineering"]')).toHaveCount(0);await expect.poll(()=>state.quotes.at(-1)?.profession?.key).toBe('alchemy');expect(current).toBeGreaterThan(0);
 state.noChanges=true;await page.locator('.profession-form').getByRole('combobox',{name:'Specialization',exact:true}).selectOption('potion');
 await expect(page.locator('#quote-panel')).toHaveCount(0);expect(state.commands).toEqual([]);
}));

test('AdminProfessionIsAvailableOnlineWithoutReasonAndUsesZeroChargePreview',async({page,request})=>fixture(request,true,async({base,state})=>{
 await login(page,base,true);await page.goto(base+'/admin/characters');
 await page.locator('.character-search-scope input').fill('Fixture');await page.getByRole('option',{name:/FixtureEngineer/}).click();
 await page.locator('.native-character-actions').getByRole('combobox',{name:'Művelet',exact:true}).selectOption('profession');
 await page.locator('.profession-form').getByRole('button',{name:'Művelet ellenőrzése',exact:true}).click();
 await expect(page.locator('.profession-summary')).toBeVisible();await expect(page.locator('.preview')).toContainText('nincs SHARD-terhelés');
 await page.locator('.preview').getByRole('button',{name:'Művelet végrehajtása',exact:true}).click();
 await expect.poll(()=>state.commands.length).toBe(1);expect(state.quotes.at(-1)).toMatchObject({kind:'admin-character',adminAction:{action:'profession',reason:''}});
}));


test('AdminProfessionPolicyRequiresExplicitOptInAndSavesFixed450WithoutChangingPrices',async({page,request})=>fixture(request,true,async({base,state})=>{
 state.settings.professions={configured:false,allowedProfessions:['engineering','alchemy','first-aid'],recipeModes:['trainer','all'],defaultRecipeMode:'all'};
 const prices=structuredClone(state.settings.prices),market=structuredClone(state.settings.market);
 await login(page,base,true);await page.goto(base+'/admin/commerce');
 const configured=page.getByLabel('A profession konfigurációt ellenőriztem; a bekapcsolt szolgáltatások rendelhetők.',{exact:true});
 await expect(configured).not.toBeChecked();await expect(page.locator('main')).toContainText('API 1');
 await configured.check();await page.getByLabel('Secondary professions engedélyezése',{exact:true}).uncheck();
 await page.getByLabel('Trainer',{exact:true}).uncheck();
 await page.getByRole('button',{name:'Profession és recipe szabályok mentése',exact:true}).click();
 await expect.poll(()=>state.commands.length).toBe(1);
 expect(state.settings.professions).toEqual({configured:true,allowedProfessions:['alchemy','engineering','first-aid'],recipeModes:['all'],defaultRecipeMode:'all'});
 expect(state.settings.policies).toMatchObject({professionTargetSkill:450,includeDiscoveryRecipes:true,includeSecondaryProfessions:false});
 expect(state.settings.prices).toEqual(prices);expect(state.settings.market).toEqual(market);
 await mkdir(captures,{recursive:true});await page.screenshot({path:captures+'/admin-policy-1440.png',fullPage:true,animations:'disabled'});
}));

test('ProfessionSummaryFitsFiveLanguagesAndNeverExposesNativeMetadataToPlayers',async({page,request})=>fixture(request,false,async({base})=>{
 await login(page,base);await page.goto(base+'/shop');await page.getByRole('combobox',{name:'Szolgáltatás',exact:true}).selectOption('profession');
 await expect(page.locator('.profession-summary')).toBeVisible();await page.setViewportSize({width:390,height:900});await mkdir(captures,{recursive:true});
 for(const language of ['hu','en','de','es','ru']){
  await page.locator('.language-picker select').selectOption(language);await expect(page.locator('html')).toHaveAttribute('lang',language);
  await page.locator('.service-config > label select').last().selectOption('profession');
  await expect(page.locator('.profession-summary')).toBeVisible();await fit(page);
  await expect(page.locator('.profession-form')).toContainText('Engineering');await expect(page.locator('main')).not.toContainText('catalogRevision');
  await expect(page.locator('main')).not.toContainText('0.1.0-RC1');await page.screenshot({path:captures+'/player-locale-'+language+'-390.png',fullPage:true,animations:'disabled'});
 }
}));
