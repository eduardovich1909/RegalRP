"use strict";
const fs=require("node:fs");
const path=require("node:path");
const {spawnSync}=require("node:child_process");
const root=path.resolve(__dirname,"..");
const client=path.join(root,"client_packages");
const cef=path.join(client,"interface");
// Only generated outputs. Source code and user-owned packaged cloud assets
// are deliberately kept separate.
for(const generated of [path.join(client,"main.js"),...["index.html","src","build","buildru","builden","cloud/manifest.js"].map(p=>path.join(cef,p))])
    fs.rmSync(generated,{recursive:true,force:true});
function npm(work,args) {
    const windows=process.platform==="win32";
    const run=spawnSync(windows?"cmd.exe":"npm",windows?["/d","/s","/c","npm "+args.join(" ")]:args,{
        cwd:path.join(root,work),stdio:"inherit",env:{...process.env,NODE_ENV:"production"}
    });
    if(run.error||run.status!==0)throw new Error(work+" build failed: "+(run.error?.message||run.status));
}
// ci must install devDependencies even when production compiles.
npm("src_client",["ci","--include=dev","--ignore-scripts"]);
npm("src_client",["run","build"]);
npm("src_cef",["ci","--include=dev","--ignore-scripts","--legacy-peer-deps"]);
npm("src_cef",["run","build"]);
// Preserve dynamic static-resource paths used by legacy UI modules. Do
// not package uncompiled Svelte/JS source or duplicate dependency folders.
const source=path.join(root,"src_cef","src");
function copyMedia(dir){
    for(const entry of fs.readdirSync(dir,{withFileTypes:true})){
        const file=path.join(dir,entry.name);
        if(entry.isDirectory())copyMedia(file);
        else if(entry.isFile()&&/\.(?:png|jpe?g|svg|webp|gif|webm|mp4|ogg|mp3|wav|m4a|ttf|eot|woff2?)$/i.test(entry.name)) {
            const dest=path.join(cef,"src",path.relative(source,file));fs.mkdirSync(path.dirname(dest),{recursive:true});fs.copyFileSync(file,dest);
        }
    }
}
copyMedia(source);
for(const expected of ["main.js","interface/index.html","interface/build/bundle.js","interface/build/bundle.css","interface/cloud/manifest.js",
    "interface/regal-assets.js","interface/soundapi/index.html","interface/soundapi/sound.js"])
    if(!fs.existsSync(path.join(client,expected)))throw new Error("Missing packaged client file: "+expected);
console.log("REGAL RP packaged client compiled from source.");
