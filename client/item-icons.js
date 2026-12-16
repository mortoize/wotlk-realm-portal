// Only the BLP decoder is bundled here: no Three.js, models, textures or WebGL.
import {parseBlp} from '../node_modules/@roboto_/wotlk-viewer-core/dist/formats/blp.js';
const cache=new Map(), requests=new WeakMap(), pending=[];
const limit=128, parallel=4;
let active=0, status, index;
const fallback=category=>'/icons/'+(['weapon','armor','shield','jewelry','pet','mount'].includes(category)?category:category==='companion'?'pet':'armor')+'.svg';
const media=()=>status??=fetch('/media/status').then(r=>r.ok?r.json():{ready:false}).catch(()=>({ready:false}));
async function table(name){
 const response=await fetch('/media/client/DBFilesClient/'+name+'.dbc');if(!response.ok)throw Error('Missing icon index');
 const bytes=await response.arrayBuffer(), view=new DataView(bytes);
 if(bytes.byteLength<20||view.getUint32(0,true)!==0x43424457)throw Error('Invalid icon index');
 const count=view.getUint32(4,true),size=view.getUint32(12,true),strings=20+count*size;
 if(count>200000||size<24||strings+view.getUint32(16,true)>bytes.byteLength||bytes.byteLength>64000000)throw Error('Invalid icon index');
 return {bytes,view,count,size,strings};
}
async function itemPaths(){
 return index??=Promise.all([table('Item'),table('ItemDisplayInfo')]).then(([items,displays])=>{
  const paths=new Map(), result=new Map(), decoder=new TextDecoder(), bytes=new Uint8Array(displays.bytes);
  for(let row=0;row<displays.count;row++){
   const offset=20+row*displays.size,start=displays.strings+displays.view.getUint32(offset+20,true);if(start>=bytes.length)continue;
   let end=start;while(end<bytes.length&&bytes[end]&&end-start<256)end++;
   const path=decoder.decode(bytes.subarray(start,end));if(/^[a-z0-9_ -]+$/i.test(path))paths.set(displays.view.getUint32(offset,true),path);
  }
  for(let row=0;row<items.count;row++){const offset=20+row*items.size,path=paths.get(items.view.getUint32(offset+20,true));if(path)result.set(items.view.getUint32(offset,true),'Interface/Icons/'+path);}
  return result;
 });
}
async function imageUrl(path){
 if(cache.has(path)){const hit=cache.get(path);cache.delete(path);cache.set(path,hit);return hit;}
 const promise=(async()=>{
  const response=await fetch('/media/client/'+path+'.blp');if(!response.ok)return null;
  const bytes=await response.arrayBuffer();if(bytes.byteLength<148||bytes.byteLength>2000000)return null;
  const header=new DataView(bytes);if(header.getUint32(12,true)>512||header.getUint32(16,true)>512)return null;
  const decoded=parseBlp(bytes),canvas=document.createElement('canvas');canvas.width=decoded.width;canvas.height=decoded.height;
  canvas.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(decoded.data),decoded.width,decoded.height),0,0);
  const blob=await new Promise(resolve=>canvas.toBlob(resolve));return blob?URL.createObjectURL(blob):null;
 })().catch(()=>null);
 cache.set(path,promise);
 while(cache.size>limit){const oldest=cache.keys().next().value,removed=cache.get(oldest);cache.delete(oldest);removed.then(url=>{if(url)URL.revokeObjectURL(url);});}
 return promise;
}
function drain(){
 while(active<parallel&&pending.length){
  const [image,request]=pending.shift();if(!image.isConnected||requests.get(image)!==request)continue;
  active++;
  (async()=>{
   if(!(await media()).ready)return;
   const path=request.path??(await itemPaths()).get(request.itemId);if(!path)return;
   const url=await imageUrl(path);if(url&&image.isConnected&&requests.get(image)===request){image.src=url;image.dataset.mediaIcon='true';}
  })().catch(()=>{}).finally(()=>{active--;drain();});
 }
}
const visible=new IntersectionObserver(entries=>{for(const entry of entries)if(entry.isIntersecting){visible.unobserve(entry.target);const request=requests.get(entry.target);if(request)pending.push([entry.target,request]);}drain();},{rootMargin:'80px'});
function schedule(image,request,category){
 requests.set(image,request);image.src=fallback(category);delete image.dataset.mediaIcon;
 visible.unobserve(image);visible.observe(image);
}
export function icon(image,itemId,category){if(itemId>0)schedule(image,{itemId},category);else image.src=fallback(category);}
export function iconPath(image,path){
 const normalized=String(path??'').replaceAll('\\','/').replace(/\.blp$/i,'');
 if(/^Interface\/Icons\/[a-z0-9_ -]+$/i.test(normalized))schedule(image,{path:normalized},'armor');
}

export function release(image){visible.unobserve(image);requests.delete(image);}
