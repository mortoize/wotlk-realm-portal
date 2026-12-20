import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
const url=process.env.FUNCTIONS_URL;test.skip(!url,'Set FUNCTIONS_URL to the isolated Dummy Functions host.');
const headers=(id='101')=>({'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':id,'X-Demo-Role':id==='9001'?'admin':'player'});
const get=(r,path,id)=>r.get(url+path,{headers:headers(id)});
const post=(r,path,data,id)=>r.post(url+path,{headers:headers(id),data});

test('Lifecycle enforces realm and GM scope and rejects fabricated execution',async({request})=>{
 expect((await request.get(url+'/lifecycle/options?realm=test',{headers:{'X-Portal-Service-Key':'local-ui-skeleton-only'}})).status()).toBe(403);
 expect((await get(request,'/admin/lifecycle/deleted?realm=test')).status()).toBe(403);
 expect((await get(request,'/admin/lifecycle/requests?realm=test')).status()).toBe(403);
 expect((await get(request,'/lifecycle/options?realm=absent')).status()).toBe(404);
 expect((await get(request,'/admin/lifecycle/deleted?realm=test&sort=SQL','9001')).status()).toBe(400);
 expect((await post(request,'/admin/lifecycle/restore-preview',{realm:'test',guid:'1 OR 1=1'},'9001')).status()).toBe(400);
 expect((await post(request,'/admin/lifecycle/restore',{realm:'test',guid:'701'},'9001')).status()).toBe(404);
 const restricted={...headers('9001'),'X-Demo-Security-Only':'true'};
 expect((await request.get(url+'/admin/lifecycle/deleted?realm=test',{headers:restricted})).status()).toBe(403);
});

test('Lifecycle persists an unverified draft, replays safely, separates owners and cancels without native effects',async({request})=>{
 const options=await(await get(request,'/lifecycle/options?realm=test','9001')).json();
 const update={requestId:randomUUID(),policy:{...options.policy,migrationEnabled:true,sourceRealms:['Icecrown'],accountLimit:1}};
 const saved=await post(request,'/admin/lifecycle/policy',update,'9001');expect(saved.status()).toBe(200);
 expect((await post(request,'/admin/lifecycle/policy',update,'9001')).status()).toBe(200);
 expect((await post(request,'/admin/lifecycle/policy',{...update,policy:{...update.policy,accountLimit:2}},'9001')).status()).toBe(409);
 const input={requestId:randomUUID(),realm:'test',sourceRealm:'Icecrown',sourceName:'Sourcehero'};
 const response=await post(request,'/lifecycle/drafts',input);expect(response.status(),await response.text()).toBe(200);const row=await response.json();
 expect(row.status).toBe('verification-pending');expect(row.canSubmit).toBe(false);expect(row.targetCharacterId).toBeNull();
 expect((await(await post(request,'/lifecycle/drafts',input)).json()).id).toBe(row.id);
 expect((await post(request,'/lifecycle/drafts',{...input,sourceName:'Otherhero'})).status()).toBe(409);
 expect((await(await get(request,'/lifecycle/requests?realm=test','102')).json()).total).toBe(0);
 expect((await post(request,'/lifecycle/actions',{id:row.id,action:'cancel'},'102')).status()).toBe(404);
 expect((await post(request,'/lifecycle/actions',{id:row.id,action:'submit'})).status()).toBe(409);
 expect((await(await post(request,'/lifecycle/actions',{id:row.id,action:'cancel'})).json()).status).toBe('cancelled');
 const deleted=await(await get(request,'/admin/lifecycle/deleted?realm=test&account=testaccount','9001')).json();expect(deleted.rows).toHaveLength(1);
 const preview=await(await post(request,'/admin/lifecycle/restore-preview',{realm:'test',guid:deleted.rows[0].guid},'9001')).json();expect(preview.canRestore).toBe(false);expect(preview.blockers.length).toBeGreaterThan(0);
});
