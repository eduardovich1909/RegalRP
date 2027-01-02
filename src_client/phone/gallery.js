const {CAPACITY,storedLink,displayLink,parseRows,orderedRows}=require('../../shared/phone-gallery.cjs');
const clientName='client.phone.',rpcName='rpc.phone.',serverName='server.phone.';
phoneData.gallery=[];
let owner=null,scope=null,sequence=0,activeRequest=null,load=null,loadCounter=0,lastLoad=-Infinity;
const pending=new Map();
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const validScope=value=>typeof value==='string'&&/^[0-9a-f]{32}$/.test(value);
const current=()=>owner!==null&&owner===actor()&&validScope(scope);
const eligible=()=>global.loggedin===true&&global.isPhoneOpen===true&&current();
function publish(){
    // Metadata only. CEF's Photo component is the only image consumer, after
    // its actual gallery/picker is visible. The capability never reaches CEF.
    if(eligible())mp.gui?.emmit?.(`window.regalPhoneGallery.replace(${owner}, ${JSON.stringify(phoneData.gallery)});`);
    else mp.gui?.emmit?.('window.regalPhoneGallery.clear();');
}
function finish(request,success){
    if(request.resolve){clearTimeout(request.timer);request.resolve(success);request.resolve=null;}
    if(activeRequest===request.id)activeRequest=null;
}
function clearLoad(){if(load){clearTimeout(load.timer);load=null;}}
function reset(){
    clearLoad();for(const request of pending.values())finish(request,false);
    pending.clear();activeRequest=null;owner=null;scope=null;lastLoad=-Infinity;phoneData.gallery=[];publish();
}
function prewarm(){
    const id=actor(),now=Date.now();if(!id||global.loggedin!==true||current()||load||now-lastLoad<3000||loadCounter>=2147483647)return;
    lastLoad=now;const request=++loadCounter;load={actor:id,request,timer:null};
    load.timer=setTimeout(()=>{if(load?.request===request){clearLoad();publish();}},8000);
    try{mp.events.callRemote(serverName+'gallery.load',id,request);}catch{clearLoad();publish();}
}
function ownsLoad(request,id){return load!==null&&load.request===request&&load.actor===id&&id===actor();}
gm.events.add('client.regal.ui.prewarm',id=>{if(id===actor())prewarm();});
gm.events.add('client.regal.profile.scope',id=>{if(id!==actor())reset();});
gm.events.add('client.character.selection.accepted',reset);
gm.events.add('toslots',reset);
gm.events.add('client:OnSelectCharacterv2',reset);
gm.events.add('client:OnCreateCharacterv2',reset);
gm.events.add(clientName+'gallery.open',()=>{publish();prewarm();});
gm.events.add(clientName+'gallery.close',()=>mp.gui?.emmit?.('window.regalPhoneGallery.clear();'));
gm.events.add(clientName+'gallery.refresh',()=>{if(global.isPhoneOpen===true){publish();prewarm();}});
gm.events.add(clientName+'gallery.error',(request,id)=>{if(ownsLoad(request,id)){clearLoad();publish();}});
gm.events.add(clientName+'initGallery',(request,id,nextScope,json)=>{
    if(!ownsLoad(request,id))return;
    clearLoad();const rows=parseRows(json);
    if(rows===null||!validScope(nextScope)){publish();return;}
    owner=id;scope=nextScope;phoneData.gallery=rows;publish();
});
rpc.register(rpcName+'getGallery',()=>JSON.stringify(eligible()?orderedRows(phoneData.gallery):null));
gm.events.add(clientName+'addGallery',(link,id)=>{
    if(!eligible()||id!==owner||!displayLink(link)||phoneData.gallery.length>=CAPACITY||phoneData.gallery.some(row=>row[0]===link))return;
    mp.events.callRemote(serverName+'addGallery',link,owner,scope);
});
// A delete resolves only after the actual owner's server list changed.
rpc.register(rpcName+'deleteGallery',value=>{
    const link=value?.link;
    if(!eligible()||value?.actor!==owner||!storedLink(link)||activeRequest!==null||sequence>=2147483647||!phoneData.gallery.some(row=>row[0]===link))return false;
    const id=++sequence;
    return new Promise(resolve=>{
        const request={id,link,actor:owner,scope,resolve,timer:null};
        pending.set(id,request);activeRequest=id;
        for(const [oldId,old] of pending){if(pending.size<=32)break;if(!old.resolve)pending.delete(oldId);}
        request.timer=setTimeout(()=>finish(request,false),8000);
        try{mp.events.callRemote(serverName+'dellGallery',link,id,owner,scope);}catch{pending.delete(id);finish(request,false);}
    });
});
gm.events.add(clientName+'galleryDeleteAccepted',(id,link,accepted,who,sessionScope)=>{
    const request=pending.get(id);
    if(!current()||who!==owner||sessionScope!==scope||!request||request.actor!==owner||request.scope!==scope||request.link!==link||typeof accepted!=='boolean')return;
    pending.delete(id);
    if(accepted){phoneData.gallery=phoneData.gallery.filter(row=>row[0]!==link);publish();}
    finish(request,accepted);
});
gm.events.add(clientName+'pushGallery',(id,sessionScope,json)=>{
    if(!current()||id!==owner||sessionScope!==scope)return;
    let row;try{row=parseRows([JSON.parse(json)])?.[0];}catch{return;}
    if(!row||!displayLink(row[0])||phoneData.gallery.length>=CAPACITY||phoneData.gallery.some(old=>old[0]===row[0]))return;
    phoneData.gallery.push(row);publish();
});
