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

test('service key, player/admin boundary and public armory projection', async ({ request }) => {
  expect((await request.get(`${url}/bootstrap`)).status()).toBe(401);
  const player = await (await request.get(`${url}/bootstrap`, { headers })).json();
  expect(player.account).toEqual({ authDomainId: 'family-auth', accountId: '101', name: 'TESTACCOUNT', isAdmin: false });
  expect(player).not.toHaveProperty('admin'); expect(player.characters.map(c => c.accountId)).toEqual(['101', '101', '101']);
  expect((await cmd(request, 'SaveSettings', { settings: {} })).status()).toBe(403);
  const armory = await (await request.get(`${url}/armory`, { headers })).json();
  expect(Object.keys(armory.rows[0]).sort()).toEqual(['achievementPoints','averageItemLevel','classKey','faction','guild','honorableKills','id','level','name','online','race','realmId','spec']);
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
  expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'failed'},admin)).status()).toBe(400);
  expect((await cmd(request,'ResolveOrder',{quoteId:order.id,value:'failed',reason:'Dummy egyeztetés'},admin)).ok()).toBe(true);
  const end=await (await request.get(`${url}/bootstrap`,{headers})).json();expect(end.wallet).toEqual({total:'25',held:'0',available:'25'});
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
    expect(result.snapshot.characters.find(c=>c.id==='p1').professions.find(p=>p.key==='alchemy')).toEqual({key:'alchemy',name:'Alchemy',rank:450,knownRecipes:5,secondary:false});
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
