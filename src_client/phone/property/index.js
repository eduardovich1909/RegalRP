require('./business');
require('./house');
const clientName='client.phone.', rpcName='rpc.phone.', serverName='server.phone.';
let rows=[], scope=null, state='loading', counter=0, pending=null, timer=null;
const publish=()=>mp.gui.emmit("window.listernEvent('phoneMainPropertyLoad');");
function clearPending(){if(timer!==null)clearTimeout(timer);timer=null;pending=null;}
function reset(next){rows=[];scope=null;state=next;}
function fail(request){if(pending!==request)return;clearPending();reset('error');publish();}
function parseRows(raw){
    const source=JSON.parse(raw);if(!Array.isArray(source))throw Error('Invalid property catalogue');
    const seen=new Set(),result=[];
    for(const row of source){
        if(!Array.isArray(row)||![0,1].includes(row[0])||typeof row[1]!=='boolean'||(row[0]===1&&!row[1])||!Number.isSafeInteger(row[2])||row[2]<0)continue;
        const key=`${row[0]}:${row[2]}`;if(seen.has(key))continue;
        seen.add(key);result.push({type:row[0],isOwner:row[1],id:row[2]});
    }
    return result;
}
gm.events.add(clientName+'loadProperty',()=>{
    clearPending();reset('loading');counter=counter>=2147483647?1:counter+1;pending=counter;
    const request=pending;timer=setTimeout(()=>fail(request),8000);
    mp.events.callRemote(serverName+'loadProperty',request);
});
gm.events.add(clientName+'propertyInit',(raw,actor,request)=>{
    if(pending===null||pending!==request)return;
    try{
        if(!Number.isSafeInteger(actor)||actor<=0)throw Error('Invalid character');
        const parsed=parseRows(raw);clearPending();rows=parsed;scope=actor;state='ready';publish();
    }catch{fail(request);}
});
gm.events.add(clientName+'propertyError',fail);
gm.events.add(clientName+'cancelProperty',()=>{clearPending();reset('loading');});
rpc.register(rpcName+'getProperty',()=>JSON.stringify(rows));
rpc.register(rpcName+'propertyCatalog',()=>JSON.stringify({state,scope,rows}));
