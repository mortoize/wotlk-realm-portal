import {Viewer,AssetManager,HttpDataSource,GameData,CharacterBuilder,ItemBuilder,AnimationId} from '@roboto_/wotlk-viewer-core';
const states=new WeakMap();
export async function mount(host, options){
  dispose(host);const state={disposed:false};states.set(host,state);
  try{
    const response=await fetch('/media/status');const media=await response.json();
    if(!media.ready)return 'missing';
    const assets=new AssetManager(new HttpDataSource('/media/client'));
    const viewer=new Viewer({container:host,background:null});state.viewer=viewer;
    viewer.start();const data=new GameData(assets);
    const appearance=options.appearance;
    let instance;
    if(options.item&&[0,2,15,16,17].includes(options.item.equipmentSlot))instance=await new ItemBuilder(assets,data,viewer.lighting).build({itemEntry:options.item.appearanceItemId});
    else instance=await new CharacterBuilder(assets,data,viewer.lighting).build({...appearance,items:options.items,showHelm:options.helm,showCloak:options.cloak});
    if(state.disposed){instance.dispose();return 'disposed';}
    state.instance=instance;viewer.add(instance);viewer.frame();
    await instance.playAnimation(AnimationId.Stand);viewer.timeScale=matchMedia('(prefers-reduced-motion: reduce)').matches?0:1;
    return 'ready';
  }catch(error){if(state.viewer){state.viewer.dispose();state.viewer=null;}if(!state.disposed)host.replaceChildren();return error?.message?.includes('WebGL')?'webgl':'unavailable';}
}
export async function control(host, action){
 const state=states.get(host);if(!state?.instance||state.disposed)return;
 if(action==='reset')state.viewer.frame();
 else if(action==='left')state.instance.rotation.z+=Math.PI/6;
 else if(action==='right')state.instance.rotation.z-=Math.PI/6;
 else if(action==='pause')state.viewer.timeScale=state.viewer.timeScale===0?1:0;
 else await state.instance.playAnimation(action==='dance'?AnimationId.EmoteDance:AnimationId.Stand);
}
export function dispose(host){const state=states.get(host);if(!state)return;state.disposed=true;state.viewer?.dispose();host.replaceChildren();states.delete(host);}
