const {CAPACITY,storedLink,displayLink,parseRows,orderedRows}=require('../../shared/phone-gallery.cjs');
const clientName='client.phone.',rpcName='rpc.phone.',serverName='server.phone.';
phoneData.gallery=[];
let ready=false,sequence=0,activeRequest=null;
const pending=new Map();
function publish(){
    mp.gui?.emmit?.("window.listernEvent('phoneGalleryUpdated')");
    mp.gui?.emmit?.("window.listernEvent('phoneGalleryPickerUpdated')");
}
function finish(request,success){
    if(request.resolve){clearTimeout(request.timer);request.resolve(success);request.resolve=null;}
    if(activeRequest===request.id)activeRequest=null;
}
function eligible(){return global.loggedin===true&&global.isPhoneOpen===true&&ready;}
// A new character's init is an authoritative replacement, not an append. No
// acknowledgment from the previous identity may change the new owner's photos.
function replaceGallery(json){
    for(const request of pending.values())finish(request,false);
    pending.clear();activeRequest=null;
    const rows=parseRows(json);ready=rows!==null;phoneData.gallery=rows||[];publish();
}
gm.events.add(clientName+'initGallery',replaceGallery);
// Character selection/create requests precede the server's new phone init.
// Dropping the previous cache here closes the transition window as well.
gm.events.add('client:OnSelectCharacterv2',()=>replaceGallery(null));
gm.events.add('client:OnCreateCharacterv2',()=>replaceGallery(null));
rpc.register(rpcName+'getGallery',()=>JSON.stringify(eligible()?orderedRows(phoneData.gallery):null));
gm.events.add(clientName+'addGallery',link=>{
    if(!eligible()||!displayLink(link)||phoneData.gallery.length>=CAPACITY||phoneData.gallery.some(row=>row[0]===link))return;
    mp.events.callRemote(serverName+'addGallery',link);
});
// A delete is a client RPC that resolves only after the actual owner's server
// list changed. No local splice on click; missing/failed ack leaves the photo.
rpc.register(rpcName+'deleteGallery',link=>{
    if(!eligible()||!storedLink(link)||activeRequest!==null||sequence>=2147483647||!phoneData.gallery.some(row=>row[0]===link))return false;
    const id=++sequence;
    return new Promise(resolve=>{
        const request={id,link,resolve,timer:null};
        pending.set(id,request);activeRequest=id;
        // Keep only a bounded set of timed-out IDs for late confirmation;
        // never reuse an ID or accept a response belonging to another init.
        for(const [oldId,old] of pending){if(pending.size<=32)break;if(!old.resolve)pending.delete(oldId);}
        request.timer=setTimeout(()=>finish(request,false),8000);
        try{mp.events.callRemote(serverName+'dellGallery',link,id);}catch{pending.delete(id);finish(request,false);}
    });
});
gm.events.add(clientName+'galleryDeleteAccepted',(id,link,accepted)=>{
    const request=pending.get(id);
    if(!ready||!request||request.link!==link||typeof accepted!=='boolean')return;
    pending.delete(id);
    if(accepted){phoneData.gallery=phoneData.gallery.filter(row=>row[0]!==link);publish();}
    finish(request,accepted);
});
gm.events.add(clientName+'pushGallery',json=>{
    if(!ready)return;
    let row;try{row=parseRows([JSON.parse(json)])?.[0];}catch{return;}
    if(!row||!displayLink(row[0])||phoneData.gallery.length>=CAPACITY||phoneData.gallery.some(old=>old[0]===row[0]))return;
    phoneData.gallery.push(row);publish();
});
