const clientName="client.phone.", rpcName="rpc.phone.", serverName="server.phone.";
const maxRecent=35;
phoneData.recents=[];

const validNumber=n=>Number.isSafeInteger(n)&&n>0;
const validDuration=n=>Number.isSafeInteger(n)&&n>=-1;
function decodeTime(raw,encoded=false){
    try{
        const t=encoded?JSON.parse(raw):raw;
        return typeof t==='string'&&Number.isFinite(Date.parse(t))?t:null;
    }catch{return null;}
}
function append(number,time,isCall,duration){
    if(!validNumber(number)||typeof isCall!=='boolean'||!validDuration(duration)||!time)return;
    const index=phoneData.recents.findIndex(r=>r.number===number);
    if(index>=0)phoneData.recents.splice(index,1);
    phoneData.recents.push({number,time,isCall,duration});
    if(phoneData.recents.length>maxRecent)phoneData.recents.shift();
}
gm.events.add(clientName+"initRecents",json=>{
    // A SIM/character snapshot is authoritative and must never append the old owner's history.
    phoneData.recents=[];
    try{
        const items=JSON.parse(json);
        if(!Array.isArray(items))return;
        for(const row of items)if(Array.isArray(row)&&row.length>=4)
            append(row[0],decodeTime(row[1]),row[2],row[3]);
    }catch{phoneData.recents=[];}
});
gm.events.add(clientName+"addRecent",(number,isCall,time,duration=-1)=>{
    append(number,decodeTime(time,true),isCall,duration);
});
gm.events.add(clientName+"updateRecent",(number,time,duration)=>{
    const exact=decodeTime(time,true);
    if(!validNumber(number)||!exact||!validDuration(duration)||duration<0)return;
    const row=phoneData.recents.find(r=>r.number===number&&r.time===exact&&r.duration===-1);
    if(row)row.duration=duration;
});
rpc.register(rpcName+"getRecents",()=>{
    return JSON.stringify(phoneData.recents.slice().reverse().map(recent=>({
        ...global.getContact(recent.number),...recent,Number:recent.number
    })));
});
rpc.register(rpcName+"recentsClear",()=>{
    phoneData.recents=[];
    mp.events.callRemote(serverName+"recentsClear");
    return true;
});
