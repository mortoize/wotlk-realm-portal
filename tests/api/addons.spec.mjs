import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
const url=process.env.FUNCTIONS_URL;
test.skip(!url,'Set FUNCTIONS_URL to the isolated Dummy Functions host.');
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const headers={'X-Portal-Service-Key':key};
const gm={...headers,'X-Demo-Account':'9001','X-Demo-Role':'admin'};
test('Addon public projection is anonymous, bounded and omits administration',async({request})=>{
 expect(['127.0.0.1','localhost']).toContain(new URL(url).hostname);
 expect((await request.get(url+'/addons')).status()).toBe(401);
 const response=await request.get(url+'/addons',{headers});expect(response.status()).toBe(200);
 const data=await response.json();expect(data.rows.length).toBeLessThanOrEqual(12);expect(JSON.stringify(data)).not.toMatch(/GitHubToken|tokenConfigured|assetPattern|requestId|lease|revision|sources/i);
 expect((await request.get(url+'/addons?pageSize=10000',{headers})).status()).toBe(400);
 expect((await request.get(url+'/addons?category=private',{headers})).status()).toBe(400);
 expect((await request.get(url+'/addons/download/invalid/stable',{headers})).status()).toBe(404);
});
test('Addon administration requires GM and supports optimistic revision and idempotent retry',async({request})=>{
 expect((await request.get(url+'/admin/addons',{headers})).status()).toBe(403);
 expect((await request.get(url+'/admin/addons',{headers:{...headers,'X-Demo-Account':'101','X-Demo-Role':'player'}})).status()).toBe(403);
 const admin=await(await request.get(url+'/admin/addons',{headers:gm})).json();const name='Fixture-'+randomUUID();
 const command={requestId:randomUUID(),revision:admin.revision,action:'save',source:{id:'',repository:name,name,description:'Isolated API test',category:'Utilities',assetPattern:'Fixture-*.zip',enabled:false,sortOrder:1000}};
 const first=await request.post(url+'/admin/addons',{headers:gm,data:command});expect(first.status()).toBe(200);const changed=await first.json();
 const replay=await request.post(url+'/admin/addons',{headers:gm,data:command});expect(replay.status()).toBe(200);expect((await replay.json()).revision).toBe(changed.revision);
 expect((await request.post(url+'/admin/addons',{headers:gm,data:{...command,requestId:randomUUID()}})).status()).toBe(409);
 const row=changed.sources.find(x=>x.source.name===name);expect(row).toBeTruthy();
 expect((await request.post(url+'/admin/addons',{headers:gm,data:{requestId:randomUUID(),revision:changed.revision,action:'delete',id:row.source.id}})).status()).toBe(200);
});
