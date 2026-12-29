import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import assert from "node:assert/strict";
import {fileURLToPath} from "node:url";
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),"..");
const read=p=>fs.readFileSync(path.join(root,p),"utf8");
const interfaceRoot="client_packages/interface/";
const oldHost=["rage"+"mp"+".pro","red"+"age"+".net","praleska"+".pro"];
const oldLink=new RegExp(oldHost.map(h=>h.replaceAll(".","\\.")).join("|"),"i");
let count=0;
function check(condition,label){assert.ok(condition,label);count++;}
for(const file of ["README.md","src_client/utils/cef.js",interfaceRoot+"index.html",interfaceRoot+"local.html",interfaceRoot+"cloud.html",
    interfaceRoot+"build/bundle.js","client_packages/main.js",interfaceRoot+"regal-assets.js",interfaceRoot+"soundapi/sound.js","database/mainconfig.sql"])
    check(!oldLink.test(read(file)),"No pre-existing project endpoint: "+file);
check(read("src_client/utils/cef.js").includes("package://interface/index.html"),"All clients launch packaged CEF");
const manifest=read(interfaceRoot+"cloud/manifest.js");
const preview={location:{href:"http://127.0.0.1:8888/index.html",origin:"http://127.0.0.1:8888"},URL,Element:class{},HTMLImageElement:class{},
    MutationObserver:class{observe(){}},document:{documentElement:{},addEventListener(){}}};
preview.window=preview;
vm.runInNewContext(manifest,preview);
vm.runInNewContext(read(interfaceRoot+"regal-assets.js"),preview);
const resolve=preview.regalAssets;
check(preview.document.cloud==="cloud/","Packaged asset base");
check(resolve.image("cloud/contacts/ra.svg")==="cloud/contacts/ra.svg","Existing local logo avatar");
check(resolve.image("cloud/inventoryItems/items/999999.png")==="cloud/fallback/image.svg","Missing item image fallback");
check(resolve.image("https://cdn."+oldHost[0]+"/cloud/contacts/ra.svg")==="cloud/contacts/ra.svg","Prior CDN local mapping");
check(resolve.image("https://api."+oldHost[1]+"/avatar.png")==="cloud/fallback/image.svg","Prior network avatar blocked");
check(resolve.media("https://"+oldHost[0]+"/cloud/animations/missing.webm")==="","Unavailable video disabled");
check(resolve.radioStations.every(v=>v===""||v.startsWith("cloud/radio/")),"No default external radio");
check(resolve.image("javascript:alert(1)")==="cloud/fallback/image.svg","Untrusted image scheme blocked");
check(resolve.image("cloud/../src/foo.png")==="cloud/fallback/image.svg","Asset traversal rejected");
class FakeAudio{
    static instances=[];
    constructor(url){this.url=url;this.volume=1;this.loop=false;this.duration=100;this.paused=true;this.events={};FakeAudio.instances.push(this);}
    pause(){this.paused=true;}
    removeAttribute(){this.url="";}
    addEventListener(name,fn){this.events[name]=fn;}
    play(){this.paused=false;return Promise.resolve();}
}
const ended=[];
const audioContext={regalCloudFiles:["sound/ui.ogg","radio/station-1.ogg"],Audio:FakeAudio,mp:{trigger:(...x)=>ended.push(x)},setTimeout:(fn)=>fn()};
audioContext.window=audioContext;
vm.runInNewContext(read(interfaceRoot+"soundapi/sound.js"),audioContext);
audioContext.playSound(JSON.stringify({id:"local",sound:"ui",volume:.5}));
check(FakeAudio.instances.at(-1).url==="../cloud/sound/ui.ogg"&&FakeAudio.instances.at(-1).volume===.5,"Local named sound");
audioContext.play3DSound(JSON.stringify({id:"pos",sound:"cloud/sound/ui.ogg",volume:1,x:4,y:0,z:0,maxDistance:10}));
const positional=FakeAudio.instances.at(-1);check(positional.volume>0&&positional.volume<1,"Distance attenuates spatial audio");
audioContext.setMuted(JSON.stringify({id:"pos",mute:true}));check(positional.volume===0,"Spatial mute");
audioContext.setMuted(JSON.stringify({id:"pos",mute:false}));audioContext.updatePlayerSoundPos(JSON.stringify({px:4,py:0,pz:0}));check(positional.volume===1,"Listener follows position");
audioContext.stopSound("pos");check(positional.paused,"Spatial stop");
const oldCount=FakeAudio.instances.length;
audioContext.playSound(JSON.stringify({id:"missing",sound:"https://"+oldHost[0]+"/audio.ogg"}));
check(FakeAudio.instances.length===oldCount&&ended.some(a=>a[2]==="missing"),"External or missing audio leaves no pending sound");
audioContext.play2DRadio(JSON.stringify({url:"https://radio."+oldHost[1]+"/radio.mp3",volume:1}));
check(FakeAudio.instances.length===oldCount,"External radio is not fetched");
audioContext.play2DRadio(JSON.stringify({url:"cloud/radio/station-1.ogg",volume:.4}));
check(FakeAudio.instances.at(-1).url==="../cloud/radio/station-1.ogg","Authorized packaged radio");
audioContext.stop2DRadio();check(FakeAudio.instances.at(-1).paused,"Radio stop");
console.log(count+" local asset, packaged build and sound bridge checks passed");

await import("./regal-inventory-icons.mjs");

await import("./regal-vehicle-art.mjs");
