(function (global) {
    "use strict";
    const files=new Set(Array.isArray(global.regalCloudFiles)?global.regalCloudFiles:[]);
    const sounds=new Map();
    const listener={x:0,y:0,z:0};
    let radio=null;
    const clamp=n=>Math.min(1,Math.max(0,Number.isFinite(Number(n))?Number(n):0));
    const validNumber=(n,fallback=0)=>Number.isFinite(Number(n))?Number(n):fallback;
    function parse(value){try{return typeof value==="string"?JSON.parse(value):value;}catch(_){return null;}}
    function safePath(path){return typeof path==="string"&&/^[a-zA-Z0-9_./ -]+$/.test(path)&&!path.split("/").some(s=>!s||s==="."||s==="..");}
    function localSound(value,radioOnly=false) {
        if(typeof value!=="string")return null;
        const path=value.replace(/^\.\//,"").replace(/^cloud\//,"");
        if(!safePath(path)||radioOnly&&!path.startsWith("radio/"))return null;
        const candidates=path.includes(".")?[path,"sound/"+path]:
            [path+".ogg",path+".mp3",path+".wav","sound/"+path+".ogg","sound/"+path+".mp3","sound/"+path+".wav"];
        const file=candidates.find(p=>files.has(p)&&/\.(ogg|mp3|wav|m4a|opus|flac)$/i.test(p)&&(!radioOnly||p.startsWith("radio/")));
        return file?"../cloud/"+file:null;
    }
    function finish(id,notify=true){
        const record=sounds.get(String(id));
        if(!record)return;
        sounds.delete(String(id));
        record.audio.pause();record.audio.removeAttribute("src");
        if(notify&&global.mp&&typeof global.mp.trigger==="function")global.mp.trigger("sounds.trigger","onEnd",record.id);
    }
    function refresh(record) {
        let volume=record.volume;
        if(record.position) {
            const dx=record.position.x-listener.x,dy=record.position.y-listener.y,dz=record.position.z-listener.z;
            const distance=Math.hypot(dx,dy,dz);
            const ref=Math.max(.1,record.ref||1),range=Math.max(ref,record.range||10);
            volume*=distance>=range?0:ref/(ref+Math.max(0,distance-ref)*(record.rolloff||1));
        }
        record.audio.volume=record.muted?0:clamp(volume);
    }
    function play(value,spatial) {
        const data=parse(value);if(!data||data.id==null)return;
        const id=String(data.id);finish(id,false);
        const url=localSound(data.sound);
        if(!url) {
            setTimeout(()=>{if(global.mp&&typeof global.mp.trigger==="function")global.mp.trigger("sounds.trigger","onEnd",data.id);},0);
            return;
        }
        const audio=new Audio(url);
        const record={id:data.id,audio,volume:clamp(data.volume==null?1:data.volume),muted:false,
            position:spatial?{x:validNumber(data.x),y:validNumber(data.y),z:validNumber(data.z)}:null,
            range:validNumber(data.maxDistance,10),ref:validNumber(data.refDistance,1),rolloff:validNumber(data.rolloffFactor,1)};
        sounds.set(id,record);
        audio.loop=Boolean(data.loop);
        audio.addEventListener("ended",()=>{if(sounds.get(id)===record)finish(id);},{once:true});
        audio.addEventListener("error",()=>{if(sounds.get(id)===record)finish(id);},{once:true});
        if(Number(data.startOffsetPercent)>0)audio.addEventListener("loadedmetadata",()=>{
            if(Number.isFinite(audio.duration))audio.currentTime=Math.min(audio.duration*.999,audio.duration*clamp(Number(data.startOffsetPercent)/100));
        },{once:true});
        refresh(record);
        audio.play().catch(()=>{if(sounds.get(id)===record)finish(id);});
    }
    global.playSound=data=>play(data,false);
    global.play3DSound=data=>play(data,true);
    global.stopSound=id=>finish(id,false);
    global.updatePlayerSoundPos=value=>{
        const d=parse(value);if(!d)return;
        listener.x=validNumber(d.px);listener.y=validNumber(d.py);listener.z=validNumber(d.pz);
        for(const record of sounds.values())refresh(record);
    };
    global.updateSoundPos=value=>{
        const d=parse(value);if(!d)return;
        const record=sounds.get(String(d.id));if(!record)return;
        record.position={x:validNumber(d.x),y:validNumber(d.y),z:validNumber(d.z)};refresh(record);
    };
    global.setMuted=value=>{
        const d=parse(value);if(!d)return;
        const record=sounds.get(String(d.id));if(record){record.muted=Boolean(d.mute);refresh(record);}
    };
    global.stop2DRadio=()=>{if(radio){radio.pause();radio.removeAttribute("src");radio=null;}};
    global.volume2DRadio=value=>{if(radio)radio.volume=clamp(value);};
    global.play2DRadio=value=>{
        const d=parse(value);global.stop2DRadio();
        if(!d)return;
        const url=localSound(d.url,true);if(!url)return;
        const current=new Audio(url);radio=current;current.loop=true;current.volume=clamp(d.volume);
        current.play().catch(()=>{if(radio===current)global.stop2DRadio();});
    };
})(window);
