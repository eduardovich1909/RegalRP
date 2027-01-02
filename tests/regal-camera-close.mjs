import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source=readFileSync(new URL('../src_client/phone/camera/index.js',import.meta.url),'utf8').replace(/^import .*?from '\.\/data'\s*$/m,'');
function runtime(phoneOpen=true){
  const events=new Map(), rendered=new Set(), calls=[], releases=new Set();
  const nativeControl={disableControlAction:(g,k)=>calls.push(['disable',g,k]),isDisabledControlJustReleased:(g,k)=>releases.delete(g+':'+k),isControlJustPressed:()=>false,isControlPressed:()=>false};
  const global={isPhoneOpen:phoneOpen,localplayer:{getHealth:()=>100,vehicle:null,isFalling:()=>false,isJumping:()=>false,isSwimming:()=>false,setConfigFlag:()=>{},clearFacialIdleAnimOverride:()=>{}},menuClose:()=>calls.push(['menuClose']),menuOpen:(controls)=>calls.push(['menuOpen',controls])};
  const mp={gui:{emmit:command=>calls.push(['cef',command])},game:{ui:{displayRadar:v=>calls.push(['radar',v])},mobile:{createMobilePhone:()=>{},setMobilePhoneScale:()=>{},cellCamActivate:v=>calls.push(['cam',v])},controls:nativeControl,cam:{doScreenFadeIn:()=>{},doScreenFadeOut:()=>{}},waitAsync:async()=>{}},events:{add:(name,fn)=>{if(name==='render')rendered.add(fn)},remove:(name,fn)=>{if(name==='render')rendered.delete(fn)},callRemote:(...args)=>calls.push(['remote',...args])}};
  const ctx=vm.createContext({global,gm:{events:{add:(name,fn)=>events.set(name,fn)}},mp,nativeInvoke:()=>{},translateText:x=>x,timeCycle:['none'],animationList:[{name:'None'}],faceAnimList:[{name:'None'}],clampMin:x=>x,console});
  vm.runInContext(source,ctx);
  calls.length=0;
  return {events,rendered,calls,releases,global,open(){events.get('camera.open')();},async render(){for(const fn of [...rendered])await fn()},closeEvents(){return calls.filter(x=>x[0]==='cef'&&x[1].includes('camera.close'))}};
}
test('native Escape cancels camera when CEF does not receive keyboard input', async()=>{
 const r=runtime();r.open();
 assert.equal(r.global.phoneCameraOpen,true);
 r.releases.add('0:200');await r.render();
 assert.equal(r.global.phoneCameraOpen,false,'native disabled Escape release must close camera');
 assert.equal(r.rendered.size,0,'camera render must be removed');
 assert.deepEqual(r.closeEvents(),[['cef','window.events.callEvent("camera.close", false)']]);
 assert.equal(r.calls.at(-1)[0],'menuOpen');
 assert.deepEqual(r.calls.at(-1),['menuOpen',true]);
});
test('CEF and native close signals are idempotent and preserve phone menu',async()=>{
 const r=runtime();r.open();r.events.get('camera.close')();
 r.events.get('camera.close')();await r.render();
 assert.equal(r.closeEvents().length,1,'duplicate close must not reopen/reset UI');
 assert.equal(r.global.phoneCameraOpen,false);
 assert.equal(r.rendered.size,0);
});
test('closing a camera opened outside the phone restores the owning menu',async()=>{
 const r=runtime(false);r.open();r.releases.add('0:200');await r.render();
 assert.equal(r.global.phoneCameraOpen,false);
 assert.deepEqual(r.calls.at(-1),['menuOpen',undefined]);
});
test('obsolete TAB free-camera event is no longer available',()=>{
 const r=runtime();r.open();
 assert.equal(r.events.has('camera.freemode'),false,'free-camera toggle removed');
 assert.equal(r.global.phoneCameraOpen,true);
});
test('popup TAB does not trigger a camera action',()=>{
 const path=new URL('../src_cef/src/popups/camera/index.svelte',import.meta.url);
 const script=readFileSync(path,'utf8').match(/<script>([\s\S]*?)<\/script>/)[1]
   .replace(/^\s*import .*$/gm,'').replace(/^\s*export let popupData;$/m,'').replace(/\$router/g,'router');
 const calls=[];
 const ctx=vm.createContext({router:{opacity:1},executeClient:(...args)=>calls.push(args),onMount:()=>{},onDestroy:()=>{},translateText:x=>x,popupData:null,window:{router:{setPopUp:()=>{}}}});
 vm.runInContext(script+'\n;globalThis.handleKey=onKeyUp;',ctx);
 ctx.handleKey({keyCode:9});
 assert.deepEqual(calls,[],'TAB must not call native free-mode handler');
 ctx.handleKey({keyCode:27});
 assert.deepEqual(calls,[['camera.close']]);
});
test('closing phone before delayed camera launch leaves no stale popup or camera',async()=>{
 const path=new URL('../src_cef/src/views/player/hudevo/phonenew/components/camera/index.svelte',import.meta.url);
 const script=readFileSync(path,'utf8').match(/<script>([\s\S]*?)<\/script>/)[1].replace(/^\s*import .*$/gm,'');
 const tasks=new Map(),calls=[];let mount,destroy,next=0;
 const phoneClass={classList:{add(){},remove(){}}};
 const ctx=vm.createContext({document:{querySelector:()=>phoneClass},window:{router:{setPopUp:(...args)=>calls.push(['popup',...args])}},setTimeout:cb=>{const key=++next;tasks.set(key,cb);return key},clearTimeout:key=>tasks.delete(key),
 get:store=>store.value,charUUID:{value:77},onMount:cb=>{mount=cb},onDestroy:cb=>{destroy=cb},executeClient:(...args)=>calls.push(['native',...args]),executeClientToGroup:()=>{},addListernEvent:()=>{},currentPage:{set:()=>{}},tick:async()=>{}});
 vm.runInContext(script,ctx);
 const mountCleanup=mount();if(typeof mountCleanup==='function')mountCleanup();if(destroy)destroy();
 for(const cb of [...tasks.values()])await cb();
 for(const cb of [...tasks.values()])await cb();
 assert.equal(calls.length,0,'closed phone must not open camera after transition timer');
});
test('a late phone-originated camera launch cannot reopen a closed phone',()=>{
 const r=runtime(false);
 r.events.get('camera.open')(true,true);
 assert.equal(r.global.phoneCameraOpen,false,'closed phone must not enter native camera');
 assert.equal(r.rendered.size,0);
 assert.deepEqual(r.closeEvents(),[['cef','window.events.callEvent("camera.close", false)']]);
});
test('successful capture preserves the true close payload',()=>{
 const r=runtime();r.open();r.events.get('camera.close')(true);
 assert.deepEqual(r.closeEvents(),[['cef','window.events.callEvent("camera.close", true)']]);
 assert.equal(r.global.phoneCameraOpen,false);
 assert.equal(r.rendered.size,0);
});

test('phone camera upload is bound to the character who launched it',()=>{
 const path=new URL('../src_cef/src/views/player/hudevo/phonenew/components/camera/index.svelte',import.meta.url);
 const script=readFileSync(path,'utf8').match(/<script>([\s\S]*?)<\/script>/)[1].replace(/^\s*import .*$/gm,'');
 const calls=[],charUUID={value:77};let listener;
 const ctx=vm.createContext({get:store=>store.value,charUUID,onMount:()=>{},addListernEvent:(_,fn)=>listener=fn,displayLink:x=>x,currentPage:{set(){}},executeClient:(...args)=>calls.push(args)});
 vm.runInContext(script,ctx);listener('https://i.imgur.com/one.png');assert.deepEqual(calls,[['client.phone.addGallery','https://i.imgur.com/one.png',77]]);
 charUUID.value=88;listener('https://i.imgur.com/late.png');assert.equal(calls.length,1);
});
