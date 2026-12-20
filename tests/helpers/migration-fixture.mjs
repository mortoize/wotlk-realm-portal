import {CompactEncrypt} from 'jose';
import {randomBytes,randomUUID} from 'node:crypto';
export const fixturePassword='portal-fixture-only-password';
export const sectionKeys=['equipment','inventory','bank','keyring','completed-quests','active-quests','achievements','combat-pets','companions','mounts','skills','spells','professions','talents'];
export function actorHeaders(account='101'){return {'X-Portal-Service-Key':process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only','X-Demo-Account':account,'X-Demo-Role':account==='9001'?'admin':'player'};}
export async function makeFixture(request,realm='lady'){
 const root=process.env.FUNCTIONS_URL;const h=actorHeaders('9001');
 const runtime=await(await request.get(root+'/runtime',{headers:h})).json();if(runtime.nativeConnections)throw Error('Synthetic fixture requires explicit Dummy mode.');
 const options=await(await request.get(root+'/lifecycle/options?realm='+realm,{headers:h})).json();
 const saved=await request.post(root+'/admin/lifecycle/policy',{headers:h,data:{requestId:randomUUID(),policy:{...options.policy,migrationEnabled:true,sourceRealms:['Icecrown'],accountLimit:10}}});if(!saved.ok())throw Error('Cannot enable fixture policy.');
 const name='Mg'+randomBytes(20).toString('hex').replace(/[^a-f]/g,'').slice(0,10);
 const created=await request.post(root+'/lifecycle/drafts',{headers:actorHeaders(),data:{requestId:randomUUID(),realm,sourceRealm:'Icecrown',sourceName:name}});if(!created.ok())throw Error('Cannot create fixture request.');const draft=await created.json();
 const capture=await(await request.post(root+'/lifecycle/capture',{headers:actorHeaders(),data:{id:draft.id}})).json();
 const observedAt=new Date().toISOString();
 const payload={version:1,requestId:draft.id,captureCode:capture.code,source:{guid:'0x'+randomBytes(8).toString('hex').toUpperCase(),realm:draft.sourceRealm,name:draft.sourceName,level:draft.source.level,race:draft.source.race,class:draft.source.class,gender:draft.source.gender},collectedAt:observedAt,synthetic:true,sections:sectionKeys.map(key=>({key,state:key==='combat-pets'?'not-applicable':'complete',observedAt,entries:key==='equipment'?draft.source.equipment.map((item,slot)=>({itemId:item.itemId,instance:'gear-'+slot,count:1,slot,itemString:`item:${item.itemId}:0:0:0:0:0:0:0:80`})):
 key==='professions'?draft.source.professions.map(p=>({...p,recipes:Array.from({length:2000},(_,i)=>i+1)})):
 key==='completed-quests'?[7,783]:key==='achievements'?[{id:6,criteria:[{id:1,quantity:1}]}]:[]}))};
 const envelope=await encryptFixture(payload);
 return {draft,payload,envelope,password:fixturePassword,async cancel(){const response=await request.post(root+'/lifecycle/actions',{headers:actorHeaders(),data:{id:draft.id,action:'cancel'}});if(!response.ok())throw Error('Fixture cleanup failed: '+response.status());}};
}
export function encryptFixture(payload){return new CompactEncrypt(new TextEncoder().encode(JSON.stringify(payload))).setProtectedHeader({alg:'PBES2-HS512+A256KW',enc:'A256GCM',typ:'realmportal-transfer-review+jwe'}).setKeyManagementParameters({p2c:210000,p2s:randomBytes(16)}).encrypt(new TextEncoder().encode(fixturePassword));}
export function evidenceAction(view,action){return {requestId:randomUUID(),id:view.id,revision:view.revision,planDigest:view.planDigest,action,acceptReportedIdentity:action==='approve'};}
