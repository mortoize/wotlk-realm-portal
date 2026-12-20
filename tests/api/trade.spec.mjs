import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
const url=process.env.FUNCTIONS_URL;
test.skip(!url,'Set FUNCTIONS_URL to the isolated Dummy Functions host.');
const key=process.env.BACKEND_SERVICE_KEY||'local-ui-skeleton-only';
const actor=id=>({'X-Portal-Service-Key':key,'X-Demo-Account':id,'X-Demo-Role':id==='9001'?'admin':'player'});
async function get(request,path,id='101'){return request.get(url+path,{headers:actor(id)});}
async function post(request,path,data,id='101'){return request.post(url+path,{headers:actor(id),data});}
async function reset(request,id='101'){expect((await post(request,'/commands',{requestId:randomUUID(),operation:'ResetDemo'},id)).ok()).toBe(true);}
async function create(request,kind='item',id='101',character='p1',price='7',quantity,reference){
 const assets=await (await get(request,`/trade/assets?realm=lady&character=${character}`,id)).json();const asset=assets.rows.find(x=>x.kind===kind&&(!reference||x.reference===reference));expect(asset).toBeTruthy();
 const policy=await (await get(request,'/trade/policy?realm=lady',id)).json();
 const data={requestId:randomUUID(),realm:'lady',characterId:character,asset:asset.reference,assetRevision:asset.revision,price,policyRevision:policy.revision,quantity};
 const result=await post(request,'/trade/listings',data,id);expect(result.status(),await result.text()).toBe(200);return {detail:await result.json(),data,asset};
}
test.beforeEach(async({request})=>{await reset(request);await reset(request,'102');});

test('Trade identity, scope, realm and bounded paging are enforced',async({request})=>{
 expect((await request.get(url+'/trade?realm=lady',{headers:{'X-Portal-Service-Key':key}})).status()).toBe(403);
 expect((await get(request,'/trade?realm=lady&scope=admin')).status()).toBe(403);
 expect((await get(request,'/trade?realm=unknown')).status()).toBe(404);
 expect((await get(request,'/trade?realm=lady&pageSize=10000')).status()).toBe(400);
 expect((await get(request,'/trade/assets?realm=lady&character=f1')).status()).toBe(403);
 const page=await(await get(request,'/trade?realm=lady&kind=item&pageSize=10')).json();expect(page.availability.synthetic).toBe(true);expect(page.rows.length).toBeLessThanOrEqual(10);expect(page.rows.every(x=>x.kind==='item')).toBe(true);
 expect(JSON.stringify(page)).not.toMatch(/sellerAccountId|password|soapHost|nativePayload/);
});
test('Exact instance escrow, purchase, replay and seller credit work across accounts',async({request})=>{
 const {detail,data,asset}=await create(request);expect(detail.listing.status).toBe('active');expect(detail.details).toContain('Socket: Bold Cardinal Ruby');
 const repeated=await(await post(request,'/trade/listings',data)).json();expect(repeated.listing.id).toBe(detail.listing.id);
 expect((await post(request,'/trade/listings',{...data,price:'8'})).status()).toBe(409);
 const assets=await(await get(request,'/trade/assets?realm=lady&character=p1')).json();expect(assets.rows.some(x=>x.reference===asset.reference)).toBe(false);
 expect((await post(request,'/trade/purchase',{requestId:randomUUID(),listingId:detail.listing.id,revision:detail.listing.revision,characterId:'p1'})).status()).toBe(409);
 const buy={requestId:randomUUID(),listingId:detail.listing.id,revision:detail.listing.revision,characterId:'f1'};
 const sold=await post(request,'/trade/purchase',buy,'102');expect(sold.status(),await sold.text()).toBe(200);expect((await sold.json()).listing.status).toBe('sold');
 expect((await post(request,'/trade/purchase',buy,'102')).status()).toBe(200);
 const buyer=await(await get(request,'/bootstrap','102')).json(),seller=await(await get(request,'/bootstrap')).json();expect(buyer.wallet.total).toBe('17');expect(seller.wallet.total).toBe('31');
 expect((await(await get(request,'/trade?realm=lady&scope=purchases','102')).json()).rows.some(x=>x.id===detail.listing.id)).toBe(true);
 const back=await create(request,'item','102','f1','1',undefined,asset.reference);expect((await post(request,'/trade/purchase',{requestId:randomUUID(),listingId:back.detail.listing.id,revision:back.detail.listing.revision,characterId:'p1'})).status()).toBe(200);
});
test('Gold package withdrawal and cancellation preserve the exact amount',async({request})=>{
 const before=await(await get(request,'/bootstrap')).json();const {detail,data}=await create(request,'gold','101','p1','2','123456');
 const held=await(await get(request,'/bootstrap')).json();expect(Number(before.characters.find(x=>x.id==='p1').gold)-Number(held.characters.find(x=>x.id==='p1').gold)).toBeCloseTo(12.3456,4);
 const cancel={requestId:randomUUID(),listingId:detail.listing.id,revision:detail.listing.revision};expect((await post(request,'/trade/return',cancel)).status()).toBe(200);expect((await post(request,'/trade/return',cancel)).status()).toBe(200);
 const after=await(await get(request,'/bootstrap')).json();expect(Number(after.characters.find(x=>x.id==='p1').gold)).toBe(Number(before.characters.find(x=>x.id==='p1').gold));
 expect((await(await post(request,'/trade/listings',data)).json()).listing.status).toBe('returned');
});
test('Whole character leaves seller and reaches buyer with the same GUID',async({request})=>{
 const {detail}=await create(request,'character','101','p1','5');const seller=await(await get(request,'/bootstrap')).json();expect(seller.characters.some(x=>x.id==='p1')).toBe(false);
 const response=await post(request,'/trade/purchase',{requestId:randomUUID(),listingId:detail.listing.id,revision:detail.listing.revision,characterId:null},'102');expect(response.status(),await response.text()).toBe(200);
 const buyer=await(await get(request,'/bootstrap','102')).json();expect(buyer.characters.find(x=>x.id==='p1')).toMatchObject({name:'Testpal',level:80,accountId:'102'});expect(buyer.account.accountId).toBe('102');
 const back=await create(request,'character','102','p1','1');expect((await post(request,'/trade/purchase',{requestId:randomUUID(),listingId:back.detail.listing.id,revision:back.detail.listing.revision,characterId:null})).status()).toBe(200);
});
test('Online source and stale asset revision cannot create listings',async({request})=>{
 const policy=await(await get(request,'/trade/policy?realm=lady')).json();const assets=await(await get(request,'/trade/assets?realm=lady&character=m1')).json();expect(assets.rows.every(x=>!x.eligible&&x.online)).toBe(true);
 const asset=assets.rows[0];expect((await post(request,'/trade/listings',{requestId:randomUUID(),realm:'lady',characterId:'m1',asset:asset.reference,assetRevision:asset.revision,price:'1',policyRevision:policy.revision})).status()).toBe(409);
});
test('Admin policy controls and fee revision apply to new listings',async({request})=>{
 const original=await(await get(request,'/trade/policy?realm=lady','9001')).json();const update={policy:{...original,items:false},expectedRevision:original.revision};
 expect((await post(request,'/trade/policy',update)).status()).toBe(403);const changed=await(await post(request,'/trade/policy',update,'9001')).json();expect(changed.items).toBe(false);
 const a=await(await get(request,'/trade/assets?realm=lady&character=p1')).json();const item=a.rows.find(x=>x.kind==='item');
 expect((await post(request,'/trade/listings',{requestId:randomUUID(),realm:'lady',characterId:'p1',asset:item.reference,assetRevision:item.revision,price:'1',policyRevision:changed.revision})).status()).toBe(409);
 expect((await post(request,'/trade/policy',{policy:{...changed,items:true},expectedRevision:changed.revision},'9001')).status()).toBe(200);
});
