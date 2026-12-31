import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import gallery from '../shared/phone-gallery.cjs';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');
async function bridge(){
 const events=[],notifications=[],requests=[];let resolveGet,rejectGet;
 const source=read('src_cef/src/api/imgSave.js').replace(/^import .*$/gm,'');
 const window={functionList:{cameraLink:value=>events.push(['owner',value])},notificationAdd:(...args)=>notifications.push(args),listernEvent:(key,value)=>window.functionList[key]?.(value)};
 const ctx=vm.createContext({window,document:{},displayLink:gallery.displayLink,axios:{get:(...args)=>{requests.push(args);return new Promise((res,rej)=>{resolveGet=res;rejectGet=rej;});}},console:{log(){},error(){}},setTimeout,clearTimeout,Uint8Array,btoa});
 vm.runInContext(source,ctx);return {window,events,notifications,requests,failGet:()=>rejectGet(new Error('offline')),completeGet:()=>resolveGet({})};
}
test('failed screenshot fetch exits camera loading and reports one error to the original active owner',async()=>{
 const b=await bridge();b.window.regalCameraCaptureBegin();const task=b.window.screenshot_getbase64('http://screenshots/12345.jpg');b.failGet();await task;
 assert.deepEqual(b.events,[['owner',false]]);assert.equal(b.notifications.length,1);
});
test('late capture completes only for its original listener, and cannot be routed to a new phone/chat',async()=>{
 const b=await bridge();b.window.regalCameraCaptureBegin();const task=b.window.screenshot_getbase64('http://screenshots/12345.jpg');b.window.functionList.cameraLink=v=>b.events.push(['different owner',v]);b.failGet();await task;
 assert.deepEqual(b.events,[]);assert.equal(b.notifications.length,0);
});
test('duplicate screenshot delivery and foreign source are rejected; native timeout cancels once',async()=>{
 const b=await bridge();b.window.regalCameraCaptureBegin();await b.window.screenshot_getbase64('https://evil.example/track.jpg');assert.equal(b.requests.length,0);
 assert.deepEqual(b.events,[['owner',false]]);b.window.regalCameraCaptureFailed();assert.equal(b.events.length,1);
 b.window.regalCameraCaptureBegin();const task=b.window.screenshot_getbase64('http://screenshots/12345.jpg');await b.window.screenshot_getbase64('http://screenshots/12345.jpg');assert.equal(b.requests.length,1);b.window.regalCameraCaptureFailed();b.failGet();await task;assert.equal(b.events.length,2);
});
