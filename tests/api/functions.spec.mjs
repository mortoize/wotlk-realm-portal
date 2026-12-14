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
  expect(Object.keys(armory[0]).sort()).toEqual(['classKey', 'equipment', 'level', 'name', 'realmId', 'spec']);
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
    expect(result.snapshot.characters.find(c=>c.id==='p1').professions.find(p=>p.key==='alchemy')).toEqual({key:'alchemy',name:'Alkímia',rank:450,knownRecipes:5,secondary:false});
    expect(result.snapshot.ledger.filter(l=>l.reference===order.id)).toHaveLength(1);
  }
  expect((await quote(request,fields)).status()).toBe(400);
});
