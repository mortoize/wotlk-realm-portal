import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
const root=process.env.FUNCTIONS_URL;
const headers=(id='101')=>({'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':id,'X-Demo-Role':id==='9001'?'admin':'player'});
const get=(r,path,id)=>r.get(root+path,{headers:headers(id)});
const post=(r,path,data,id)=>r.post(root+path,{headers:headers(id),data});
test.beforeEach(async({request})=>{test.skip(!root,'Set FUNCTIONS_URL to an isolated Dummy host.');const runtime=await(await get(request,'/runtime')).json();expect(runtime.mode.toLowerCase()).toBe('dummy');});
async function cancel(request,id){if(!id)return;const response=await get(request,'/account-movements/detail?id='+id);if(!response.ok())return;const row=await response.json();if(!['cancelled','completed','expired'].includes(row.status))expect((await post(request,'/account-movements/actions',{id,revision:row.revision,action:'cancel'})).status()).toBe(200);}

test('Both account consents are required through HTTP; fresh proof, privacy and cancellation preserve assets',async({request})=>{
 let id;const before=await(await get(request,'/snapshot')).json();try{
  const input={requestId:randomUUID(),kind:'transfer',realm:'lady',characterId:'p1'};
  let response=await post(request,'/account-movements/create',input);expect(response.status(),await response.text()).toBe(200);const invite=await response.json();id=invite.id;expect(invite.invitation).toHaveLength(64);expect(invite.sourceApproved||invite.targetApproved).toBe(false);
  expect((await(await post(request,'/account-movements/create',input)).json()).id).toBe(id);
  expect((await post(request,'/account-movements/join',{invitation:invite.invitation})).status()).toBe(404);
  expect((await get(request,'/account-movements/detail?id='+id,'9001')).status()).toBe(404);
  let row=await(await post(request,'/account-movements/join',{invitation:invite.invitation},'102')).json();expect(row.sourceApproved||row.targetApproved).toBe(false);expect(row.invitation).toBeNull();
  row=await(await post(request,'/account-movements/actions',{id,revision:row.revision,action:'preview'})).json();expect(row.plan.scope.blockers).toEqual([]);
  const approve={id,revision:row.revision,action:'approve',planHash:row.plan.hash,password:'DemoPass123!',code:''};
  expect((await post(request,'/account-movements/actions',{...approve,password:'WrongPass123!'})).status()).toBe(401);
  response=await post(request,'/account-movements/actions',approve);expect(response.status(),await response.text()).toBe(200);row=await response.json();expect(row.sourceApproved).toBe(true);expect(row.targetApproved).toBe(false);expect(JSON.stringify(row)).not.toContain('DemoPass123!');
  expect((await post(request,'/account-movements/actions',{id,revision:row.revision,action:'execute',planHash:row.plan.hash})).status()).toBe(409);
  expect((await post(request,'/account-movements/actions',{...approve,revision:row.revision},'9001')).status()).toBe(404);
  row=await(await post(request,'/account-movements/actions',{...approve,revision:row.revision},'102')).json();expect(row.sourceApproved&&row.targetApproved).toBe(true);expect(row.status).toBe('approved');
  await cancel(request,id);const after=await(await get(request,'/snapshot')).json();expect(after.characters).toEqual(before.characters);expect(after.wallet).toEqual(before.wallet);
 }finally{await cancel(request,id);}
});

test('Merge preview spans realms, names closure consequences and refuses online scope',async({request})=>{
 let id;try{
  const invite=await(await post(request,'/account-movements/create',{requestId:randomUUID(),kind:'merge',realm:'',characterId:null})).json();id=invite.id;
  const joined=await(await post(request,'/account-movements/join',{invitation:invite.invitation},'102')).json();
  const row=await(await post(request,'/account-movements/actions',{id,revision:joined.revision,action:'preview'})).json();
  expect(new Set(row.plan.scope.characters.map(c=>c.realm))).toEqual(new Set(['lady','test']));expect(row.plan.scope.blockers.length).toBeGreaterThan(0);expect(row.plan.scope.consequences.join(' ')).toContain('lezárul');
  expect((await post(request,'/account-movements/actions',{id,revision:row.revision,action:'approve',planHash:row.plan.hash,password:'DemoPass123!'})).status()).toBe(409);
  expect((await request.get(root+'/account-movements',{headers:{...headers(),'X-Demo-Security-Only':'true'}})).status()).toBe(403);
 }finally{await cancel(request,id);}
});
