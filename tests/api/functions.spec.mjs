import { test, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
const url = process.env.FUNCTIONS_URL;
test.skip(!url, 'Set FUNCTIONS_URL to run against the real dummy Functions container.');
const headers = { 'X-Portal-Service-Key': process.env.BACKEND_SERVICE_KEY || 'local-ui-skeleton-only', 'X-Demo-Account': '101', 'X-Demo-Role': 'player' };
const admin = { ...headers, 'X-Demo-Account': '9001', 'X-Demo-Role': 'admin' };
async function cmd(request, operation, fields = {}, h = headers) {
  return request.post(`${url}/commands`, { headers: h, data: { requestId: randomUUID(), operation, realmId: 'lady', ...fields } });
}
async function quote(request, fields) {
  return request.post(`${url}/quotes`, { headers, data: { kind: 'store', realmId: 'lady', characterId: 'p1', ...fields } });
}
test.beforeEach(async ({ request }) => { if (url) expect((await cmd(request, 'ResetDemo')).ok()).toBe(true); });

test('RealmServiceCatalogRequiresIdentityAndRejectsUnknownRealm',async({request})=>{
 const publicHeaders={'X-Portal-Service-Key':headers['X-Portal-Service-Key']};expect((await request.get(url+'/services?realm=lady',{headers:publicHeaders})).status()).toBe(403);
 expect((await request.get(url+'/services?realm=unknown',{headers})).status()).toBe(404);
 const result=await request.get(url+'/services?realm=lady',{headers});expect(result.status()).toBe(200);const body=await result.json();expect(body.realmId).toBe('lady');expect(body.services.find(x=>x.kind==='dm')).toMatchObject({available:true});expect(JSON.stringify(body)).not.toMatch(/password|soapHost|accountId/);
});

test('AcquiredDummyAccessDisappearsOnlyForItsAccountAndRealm',async({request})=>{
 const q=await (await quote(request,{kind:'dm',characterId:null})).json();expect((await cmd(request,'ConfirmQuote',{quoteId:q.id})).status()).toBe(200);
 const snapshot=await (await request.get(url+'/bootstrap',{headers})).json();const order=snapshot.orders.find(o=>o.quoteId===q.id);expect(order).toBeTruthy();expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'success'})).status()).toBe(200);
 expect((await quote(request,{kind:'dm',characterId:null})).status()).toBe(409);const own=await (await request.get(url+'/services?realm=lady',{headers})).json();expect(own.services.some(s=>s.kind==='dm')).toBe(false);
 const otherRealm=await (await request.get(url+'/services?realm=test',{headers})).json();expect(otherRealm.services.some(s=>s.kind==='dm')).toBe(true);
 const otherAccount=await (await request.get(url+'/services?realm=lady',{headers:{...headers,'X-Demo-Account':'102'}})).json();expect(otherAccount.services.some(s=>s.kind==='dm')).toBe(true);
});

test('WelcomePublicRuntimeProjectsOnlyConfiguredPlainTextAndConnectionGuide',async({request})=>{
 const before=await (await request.get(url+'/bootstrap',{headers:admin})).json();const welcome={enabled:true,messages:{hu:'Szia <b>barát</b>!',en:'Welcome!'},clientVersion:'3.3.5a (12340)',realmListHost:'wow.example.test'};
 try{expect((await cmd(request,'SaveSettings',{settings:{...before.admin.settings,welcome}},admin)).status()).toBe(200);const runtime=await (await request.get(url+'/runtime',{headers:{'X-Portal-Service-Key':headers['X-Portal-Service-Key']}})).json();expect(runtime.welcome).toEqual(welcome);expect(runtime).not.toHaveProperty('prices');expect(runtime).not.toHaveProperty('providers');expect(runtime).not.toHaveProperty('policies');}
 finally{expect((await cmd(request,'SaveSettings',{settings:before.admin.settings},admin)).status()).toBe(200);}
});

test('InvalidWelcomeHostIsRejectedWithoutChangingPublishedConfiguration',async({request})=>{
 const before=await (await request.get(url+'/bootstrap',{headers:admin})).json();const runtimeBefore=await (await request.get(url+'/runtime',{headers})).json();
 const response=await cmd(request,'SaveSettings',{settings:{...before.admin.settings,welcome:{enabled:true,clientVersion:'3.3.5a',realmListHost:'wow.example.test\nset realmlist attacker'}}},admin);expect(response.status()).toBe(400);const after=await (await request.get(url+'/runtime',{headers})).json();expect(after.welcome).toEqual(runtimeBefore.welcome);
});

test('PublicEmailTokenFieldReachesTheHandlerInsteadOfBindingInvocationCancellation',async({request})=>{
 const publicHeaders={'X-Portal-Service-Key':headers['X-Portal-Service-Key']};
 for(const token of ['', '0'.repeat(64)]){
  const response=await request.post(`${url}/security/email`,{headers:publicHeaders,data:{action:'inspect',account:'',token,password:'',confirmPassword:'',language:'hu',code:'',invocation:'business-data',cancellationToken:'business-data'}});
  expect(response.status()).toBe(409);
  expect(await response.json()).toEqual({error:'Az ellenőrző hivatkozás érvénytelen vagy lejárt.'});
 }
});

test('ForgotPasswordAcceptsTheEmptyTokenSerializedByTheWeb',async({request})=>{
 const response=await request.post(`${url}/security/email`,{headers:{'X-Portal-Service-Key':headers['X-Portal-Service-Key']},data:{action:'forgot-password',account:'MISSINGUSER',token:'',password:'',confirmPassword:'',language:'hu',code:''}});
 expect(response.status()).toBe(200);
 expect(await response.json()).toEqual({message:'Ha az accounthoz tartozik ellenőrzött e-mail-cím, elküldjük a helyreállítás lépéseit.',status:null,enrollment:null,recoveryCodes:null});
});

test('Functions owns dummy login identities and rejects invalid credentials',async({request})=>{
 const login=async(data,h=headers)=>request.post(`${url}/auth/demo-login`,{headers:h,data});
 for(const [account,area,id,isAdmin] of [['TESTACCOUNT','player','101',false],['FAMILYTEST','player','102',false],['SERVERADMIN','admin','9001',true]]){
  const response=await login({account,area,code:'123456'});expect(response.status()).toBe(200);
  expect(await response.json()).toEqual({account:{authDomainId:'family-auth',accountId:id,name:account,isAdmin,securityOnly:false}});
 }
 for(const data of [{account:'TESTACCOUNT',area:'player',code:'wrong'},{account:'TESTACCOUNT',area:'admin',code:'123456'},{account:'SERVERADMIN',area:'player',code:'123456'},{account:'TESTACCOUNT',area:'unknown',code:'123456'},{}])expect((await login(data)).status()).toBe(401);
 expect((await login({account:'TESTACCOUNT',area:'player',code:'123456'},{})).status()).toBe(401);
 expect((await request.post(`${url}/auth/demo-login`,{headers,data:null})).status()).toBe(400);
});

test('Functions status follows realm settings and probes never save or connect',async({request})=>{
 const saved=(await (await request.get(`${url}/bootstrap`,{headers:admin})).json()).admin.settings;
 const settings={...saved,realms:saved.realms.map((r,i)=>i===0?{...r,name:'Backend status fixture',enabled:false}:r)};
 try{
  expect((await cmd(request,'SaveSettings',{settings},admin)).ok()).toBe(true);
  const response=await request.get(`${url}/status`,{headers});expect(response.status()).toBe(200);
  const status=await response.json();expect(status).toMatchObject({service:'RealmPortal.Functions',mode:'dummy',nativeConnections:false});
  expect(status.realms[0]).toEqual({id:'lady',name:'Backend status fixture',online:false});
  expect(JSON.stringify(status)).not.toContain('soapHost');expect(status).not.toHaveProperty('account');
  const draft={realms:[{id:'draft',name:'Draft realm',soapHost:'never-connect.invalid',soapPort:7878,enabled:true}]};
  const probe=await request.post(`${url}/realms/check`,{headers:admin,data:draft});expect(probe.status()).toBe(200);
  expect(await probe.json()).toMatchObject({nativeConnections:false,realms:[{id:'draft',name:'Draft realm',online:true}]});
  expect((await (await request.get(`${url}/status`,{headers})).json()).realms[0].name).toBe('Backend status fixture');
  expect((await request.post(`${url}/realms/check`,{headers,data:draft})).status()).toBe(403);
  for(const realms of [null,[{...draft.realms[0],soapPort:0}],[draft.realms[0],draft.realms[0]]])expect((await request.post(`${url}/realms/check`,{headers:admin,data:{realms}})).status()).toBe(400);
 }finally{expect((await cmd(request,'SaveSettings',{settings:saved},admin)).ok()).toBe(true);}
});

test('support notes are admin-only and retained once in the Functions audit',async({request})=>{
 const payload={requestId:randomUUID(),operation:'SaveSupportNote',value:'Dummy support proof '+randomUUID()};
 expect((await request.post(`${url}/commands`,{headers,data:payload})).status()).toBe(403);
 for(let i=0;i<2;i++){
  const response=await request.post(`${url}/commands`,{headers:admin,data:payload});expect(response.status()).toBe(200);
  const result=await response.json();expect(result.snapshot.admin.audit.filter(a=>a.reason===payload.value)).toHaveLength(1);
 }
 for(const value of ['',' ', 'x'.repeat(2001)])expect((await cmd(request,'SaveSupportNote',{value},admin)).status()).toBe(400);
 const player=await (await request.get(`${url}/bootstrap`,{headers})).json();expect(player).not.toHaveProperty('admin');expect(JSON.stringify(player)).not.toContain(payload.value);
});

test('service key, player/admin boundary and public armory projection', async ({ request }) => {
  expect((await request.get(`${url}/bootstrap`)).status()).toBe(401);
  const player = await (await request.get(`${url}/bootstrap`, { headers })).json();
  expect(player.account).toEqual({ authDomainId: 'family-auth', accountId: '101', name: 'TESTACCOUNT', isAdmin: false, securityOnly: false });
  expect(player).not.toHaveProperty('admin'); expect(player.characters.map(c => c.accountId)).toEqual(['101', '101', '101']);
  expect((await cmd(request, 'SaveSettings', { settings: {} })).status()).toBe(403);
  const armory = await (await request.get(`${url}/armory`, { headers })).json();
  expect(Object.keys(armory.rows[0]).sort()).toEqual(['achievementPoints','averageItemLevel','classKey','faction','guild','honorableKills','id','isBot','level','name','online','race','realmId','spec']);
});

test('top-up is exact, idempotent and rejects a conflicting retry', async ({ request }) => {
  const payload = { requestId: randomUUID(), operation: 'TopUp', amount: '9007199254740993' };
  for (let i=0;i<2;i++) {
    const r=await request.post(`${url}/commands`, { headers, data: payload }); expect(r.ok()).toBe(true);
    expect((await r.json()).snapshot.wallet).toEqual({ total:'9007199254741017', held:'0', available:'9007199254741017' });
  }
  expect((await request.post(`${url}/commands`, { headers, data: { ...payload, amount:'10' } })).status()).toBe(409);
  expect((await cmd(request, 'TopUp', { amount:'-1' })).status()).toBe(400);
});

test('catalog eligibility, native ownership, FF and profession constraints', async ({ request }) => {
  for (const productId of ['X01','X02']) expect((await quote(request,{productId})).status()).toBe(400);
  for (const productId of ['TX1','TX2']) expect((await quote(request,{kind:'trade',productId})).status()).toBe(400);
  expect((await quote(request,{kind:'trade',productId:'T04'})).ok()).toBe(true);
  expect((await quote(request,{productId:'D01',characterId:'f1'})).status()).toBe(403);
  expect((await quote(request,{kind:'ff',characterId:null,fastForward:{mode:'prepare',classKey:'druid',level:60,gear:'heroic',spec:'Feral Bear'}})).status()).toBe(400);
  expect((await quote(request,{kind:'profession',profession:{key:'blacksmith',rank:450}})).status()).toBe(400);
  expect((await quote(request,{kind:'recipes',characterId:'m1',profession:{key:'enchanting',rank:450}})).status()).toBe(400);
});

test('daily reward once, free recovery, unknown hold and admin reconciliation', async ({ request }) => {
  expect((await cmd(request,'ClaimReward')).status()).toBe(400);
  await cmd(request,'SetActivity',{value:'bot'}); expect((await cmd(request,'ClaimReward')).status()).toBe(400);
  await cmd(request,'SetActivity',{value:'human'});
  expect((await (await cmd(request,'ClaimReward')).json()).snapshot.wallet.total).toBe('25');
  expect((await cmd(request,'ClaimReward')).status()).toBe(409);
  expect((await cmd(request,'Unstuck',{characterId:'m1'})).status()).toBe(400);
  const recovered=(await (await cmd(request,'Unstuck',{characterId:'a1'})).json()).snapshot;
  expect(recovered.characters.find(c=>c.id==='a1').position).toBe('Exodar'); expect(recovered.wallet.total).toBe('25');
  const q=await (await quote(request,{productId:'D01'})).json();
  const state=(await (await cmd(request,'ConfirmQuote',{quoteId:q.id})).json()).snapshot;
  const order=state.orders[0]; expect(state.wallet).toEqual({total:'25',held:'8',available:'17'});
  await cmd(request,'ResolveOrder',{quoteId:order.id,value:'unknown'});
  const unknown=await (await cmd(request,'ResolveOrder',{quoteId:order.id,value:'success'})).json();
  expect(unknown.snapshot.orders[0].status).toBe('unknown'); expect(unknown.snapshot.wallet.held).toBe('8');
  expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'invalid'},admin)).status()).toBe(400);
  expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'failed'},admin)).status()).toBe(200);
  expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'failed',reason:'Dummy egyeztetés'},admin)).ok()).toBe(true);
  const end=await (await request.get(`${url}/bootstrap`,{headers})).json();expect(end.wallet).toEqual({total:'25',held:'0',available:'25'});
});

test('ConfigurableDailyRewardUsesAmountForManualAndAutomaticWorldEntryOnce',async({request})=>{
 const original=(await(await request.get(`${url}/bootstrap`,{headers:admin})).json()).admin.settings;
 try{
  for(const amount of [0,-1,1000001])expect((await cmd(request,'SaveSettings',{settings:{...original,policies:{...original.policies,dailyRewardAmount:amount}}},admin)).status()).toBe(400);
  let settings={...original,automaticRewards:false,policies:{...original.policies,dailyRewardAmount:7}};
  expect((await cmd(request,'SaveSettings',{settings},admin)).status()).toBe(200);
  expect((await cmd(request,'ClaimReward')).status()).toBe(400);
  await cmd(request,'SetActivity',{value:'bot'});expect((await cmd(request,'ClaimReward')).status()).toBe(400);
  await cmd(request,'SetActivity',{value:'human'});
  const manual=await(await cmd(request,'ClaimReward')).json();expect(manual.snapshot.reward.amount).toBe(7);expect(manual.snapshot.wallet.total).toBe('31');
  expect((await cmd(request,'ClaimReward')).status()).toBe(409);
  await cmd(request,'ResetDemo');settings={...settings,automaticRewards:true};expect((await cmd(request,'SaveSettings',{settings},admin)).status()).toBe(200);
  for(const activity of ['no','pending','bot','expired']){const result=await(await cmd(request,'SetActivity',{value:activity})).json();expect(result.snapshot.wallet.total).toBe('24');}
  for(let i=0;i<2;i++){const result=await(await cmd(request,'SetActivity',{value:'human'})).json();expect(result.snapshot.wallet.total).toBe('31');expect(result.snapshot.reward.claimed).toBe(true);}
  settings={...settings,policies:{...settings.policies,dailyRewardAmount:9}};const changed=await(await cmd(request,'SaveSettings',{settings},admin)).json();expect(changed.snapshot.admin.settings.policies.dailyRewardAmount).toBe(9);
  expect((await(await cmd(request,'SetActivity',{value:'human'})).json()).snapshot.wallet.total).toBe('31');
 }finally{expect((await cmd(request,'SaveSettings',{settings:original},admin)).status()).toBe(200);}
});

test('stale admin preview and malformed theme fail as domain errors', async ({ request }) => {
  expect((await cmd(request,'CharacterAction',{characterId:'p1',value:'level',level:79,reason:'teszt',expectedRevision:0},admin)).status()).toBe(409);
  expect((await cmd(request,'ValidateTheme',{value:'{"schemaVersion":{},"kind":"theme"}'},admin)).status()).toBe(400);
});

test('recipe fulfillment charges once, and concurrent packages cannot reserve twice', async ({ request }) => {
  const fields={kind:'recipes',profession:{key:'alchemy',rank:450}};
  const first=await (await quote(request,fields)).json();
  const second=await (await quote(request,fields)).json();
  expect(first.price).toBe('3');
  const reserved=await (await cmd(request,'ConfirmQuote',{quoteId:first.id})).json();
  expect((await cmd(request,'ConfirmQuote',{quoteId:second.id})).status()).toBe(409);
  const order=reserved.snapshot.orders[0];
  for(let i=0;i<2;i++){
    const result=await (await cmd(request,'ResolveOrder',{quoteId:order.id,value:'success'})).json();
    expect(result.snapshot.wallet).toEqual({total:'21',held:'0',available:'21'});
    expect(result.snapshot.characters.find(c=>c.id==='p1').professions.find(p=>p.key==='alchemy')).toEqual({key:'alchemy',name:'Alchemy',rank:450,knownRecipes:5,secondary:false,maxRank:450,recipes:null});
    expect(result.snapshot.ledger.filter(l=>l.reference===order.id)).toHaveLength(1);
  }
  expect((await quote(request,fields)).status()).toBe(400);
});

test('public Armory pages, filters and ranks globally without private fields',async({request})=>{
 const get=async(query='')=>request.get(`${url}/armory${query}`,{headers});
 const first=await (await get()).json();expect(first).toMatchObject({total:76,page:1,pageSize:10,pages:8});expect(first.rows).toHaveLength(10);
 const next=await (await get('?page=2')).json();expect(next.rows.map(h=>h.id).some(id=>first.rows.some(h=>h.id===id))).toBe(false);
 const paladins=await (await get('?class=paladin&realm=lady')).json();expect(paladins.rows.length).toBeGreaterThan(0);for(const h of paladins.rows){expect(h.classKey).toBe('paladin');expect(h.realmId).toBe('lady');expect(h).not.toHaveProperty('accountId');expect(h).not.toHaveProperty('gold');}
 const rank=await (await get('?sort=ilvl&descending=true')).json();expect(rank.rows[0].averageItemLevel).toBe(258);
 const search=await (await get('?search=Testpal')).json();expect(search.total).toBe(1);expect(search.rows[0].id).toBe('p1');
 expect((await (await get('?search=NoSuchPlayer123')).json()).total).toBe(0);
 for(const query of ['?page=0','?pageSize=1000','?sort=account','?minLevel=81','?page=oops'])expect((await get(query)).status()).toBe(400);
});

test('public character and item projections include equipment and resolve unknown targets',async({request})=>{
 const detail=await (await request.get(`${url}/armory/lady/p1`,{headers})).json();
 expect(detail.hero).toMatchObject({id:'p1',name:'Testpal',race:'Human',classKey:'paladin'});expect(detail).not.toHaveProperty('accountId');expect(detail).not.toHaveProperty('inventory');
 expect(detail.equipment).toHaveLength(19);expect(detail.equipment.filter(s=>s.item===null)).toHaveLength(3);
 expect(detail.equipment.find(s=>s.slot===15).item).toMatchObject({id:'A17',itemId:900017,appearanceItemId:40402});
 const item=await (await request.get(`${url}/items/A17`,{headers})).json();expect(item).toMatchObject({id:'A17',name:'Frostwarden Main Hand',appearanceItemId:40402});
 expect((await request.get(`${url}/armory/test/p1`,{headers})).status()).toBe(404);
 expect((await request.get(`${url}/items/not-an-item`,{headers})).status()).toBe(404);
});


test('NativeStoreRoutesRequireIdentityAndDummyCannotClaimNativeCatalogSupport',async({request})=>{
 const service={'X-Portal-Service-Key':headers['X-Portal-Service-Key']};
 expect((await request.get(url+'/store?realm=lady')).status()).toBe(401);
 expect((await request.get(url+'/store?realm=lady',{headers:service})).status()).toBe(403);
 for(const path of ['/store?realm=lady','/store/review?realm=lady','/store/admin/lady','/store/sets?realm=lady','/store/sets?realm=lady&admin=true'])expect((await request.get(url+path,{headers:admin})).status()).toBe(501);
 for(const operation of ['preview','set-preview','set-save','set-delete','ff-import'])expect((await request.post(url+'/store/admin/lady/'+operation,{headers:admin,data:{}})).status()).toBe(501);
 expect((await request.post(url+'/store/admin/lady/policy',{headers:admin,data:{enabled:true,defaultPrice:'1',triumphPrice:'0',frostPrice:'0',revision:0}})).status()).toBe(501);
});


test('DummyStoreRejectsRareAndUncommonProductsWhileEpicAndLegendaryRemainPurchasable',async({request})=>{
 for(const productId of ['D03','D04'])expect((await quote(request,{productId})).status()).toBe(400);
 for(const productId of ['D01','D05'])expect((await quote(request,{productId})).status()).toBe(200);
});
