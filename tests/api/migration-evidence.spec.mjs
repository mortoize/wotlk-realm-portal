import {test,expect} from '@playwright/test';
import {makeFixture,actorHeaders,evidenceAction,encryptFixture} from '../helpers/migration-fixture.mjs';
const root=process.env.FUNCTIONS_URL;
test('Password package crosses independent JOSE libraries; scoped review persists and cannot execute',async({request})=>{
 test.skip(!root,'Set FUNCTIONS_URL.');const f=await makeFixture(request);try{
 const upload={id:f.draft.id,envelope:f.envelope,password:f.password,destinationName:'Newhero'};
 const bad=await request.post(root+'/lifecycle/upload',{headers:actorHeaders(),data:{...upload,password:'wrong-password'}});expect(bad.status()).toBe(400);expect(await bad.text()).not.toContain('wrong-password');
 const uploaded=await request.post(root+'/lifecycle/upload',{headers:actorHeaders(),data:upload});expect(uploaded.status()).toBe(200);const preview=await uploaded.json();expect(preview.canConfirm).toBe(true);expect(preview.sections).toHaveLength(14);expect(preview.canExecute).toBe(false);expect(preview.comparisons.every(c=>c.result==='match')).toBe(true);
 expect((await request.get(root+'/lifecycle/evidence?id='+f.draft.id,{headers:actorHeaders('102')})).status()).toBe(404);
 expect((await request.get(root+'/admin/lifecycle/evidence?id='+f.draft.id,{headers:actorHeaders()})).status()).toBe(403);
 const confirmed=await request.post(root+'/lifecycle/review',{headers:actorHeaders(),data:evidenceAction(preview,'confirm')});expect((await confirmed.json()).status).toBe('review-pending');
 const admin=await(await request.get(root+'/admin/lifecycle/evidence?id='+f.draft.id,{headers:actorHeaders('9001')})).json();expect(admin.capture).toBeNull();
 const approved=await request.post(root+'/lifecycle/review',{headers:actorHeaders('9001'),data:evidenceAction(admin,'approve')});const result=await approved.json();expect(result.status).toBe('approved');expect(result.canExecute).toBe(false);expect(result.reviews[0].acceptedReportedIdentity).toBe(true);
 const section=await(await request.get(root+`/admin/lifecycle/section?id=${f.draft.id}&section=completed-quests&page=1`,{headers:actorHeaders('9001')})).json();expect(section.rows).toEqual([7,783]);
 expect(JSON.stringify(result)).not.toContain(f.password);expect(JSON.stringify(result)).not.toContain(f.envelope);expect(result).not.toHaveProperty('payload');
 }finally{await f.cancel();}
});
test('Bound capture rejects wrong request and plaintext without storing a partial package',async({request})=>{
 test.skip(!root,'Set FUNCTIONS_URL.');const f=await makeFixture(request);try{
 for(const envelope of [JSON.stringify(f.payload),await encryptFixture({...f.payload,captureCode:'other'})]){expect((await request.post(root+'/lifecycle/upload',{headers:actorHeaders(),data:{id:f.draft.id,envelope,password:f.password,destinationName:'Newhero'}})).status()).toBe(400);}
 const view=await(await request.get(root+'/lifecycle/evidence?id='+f.draft.id,{headers:actorHeaders()})).json();expect(view.sections).toEqual([]);
 }finally{await f.cancel();}
});
