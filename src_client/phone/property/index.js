const registerPropertyRead=(name,fn)=>{rpc.register(name,fn);if(typeof global!=="undefined"){global.regalPropertyReads??=Object.create(null);global.regalPropertyReads[name.slice("rpc.phone.".length)]=fn;}};
require('./business');
require('./house');
const clientName='client.phone.', rpcName='rpc.phone.', serverName='server.phone.';
let rows=[], scope=null, state='loading', counter=0, pending=null, timer=null, receivedAt=0, lastRequest=-Infinity;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const eligible=()=>global.loggedin===true&&(global.isPhoneOpen===true||global.isTabletOpen===true)&&actor()!==null;
const fresh=()=>eligible()&&state==='ready'&&scope===actor()&&Date.now()-receivedAt<15000;
const publish=()=>mp.gui.emmit("window.listernEvent('phoneMainPropertyLoad');");
function clearPending(){if(timer!==null)clearTimeout(timer);timer=null;pending=null;}
function reset(next){rows=[];scope=null;state=next;receivedAt=0;}
function invalidate(){clearPending();reset('loading');}
function resetScope(){invalidate();if(global.isPhoneOpen===true||global.isTabletOpen===true){state='error';publish();}}
function fail(request){if(pending?.request!==request)return;clearPending();reset('error');publish();}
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
function load(force=false){
    if(!eligible()){invalidate();state='error';publish();return;}
    const id=actor();
    if(force!==true&&fresh()){publish();return;}
    if(force!==true&&pending?.actor===id){publish();return;}
    invalidate();
    if(counter>=2147483647){state='error';publish();return;}
    const request=++counter;pending={request,actor:id};
    const dispatch=()=>{
        if(pending?.request!==request||!eligible()||actor()!==id){fail(request);return;}
        lastRequest=Date.now();
        timer=setTimeout(()=>fail(request),8000);
        try{mp.events.callRemote(serverName+'loadProperty',request);}catch{fail(request);}
    };
    const delay=550-(Date.now()-lastRequest);
    if(delay>0)timer=setTimeout(dispatch,delay);else dispatch();
    publish();
}
gm.events.add(clientName+'loadProperty',load);
gm.events.add(clientName+'property.open',()=>load());
gm.events.add(clientName+'property.close',invalidate);
gm.events.add('client.character.selection.accepted',resetScope);
gm.events.add('client:OnSelectCharacterv2',resetScope);
gm.events.add('client:OnCreateCharacterv2',resetScope);
gm.events.add('toslots',resetScope);
gm.events.add(clientName+'propertyInit',(raw,id,request)=>{
    if(pending?.request!==request)return;
    try{
        if(!eligible()||id!==actor()||id!==pending.actor)throw Error('Invalid character');
        const parsed=parseRows(raw);clearPending();rows=parsed;scope=id;state='ready';receivedAt=Date.now();publish();
    }catch{fail(request);}
});
gm.events.add(clientName+'propertyError',fail);
// Returning from a detail or leaving it after a possible mutation invalidates
// the list. There is no cached authority for a house/business action.
gm.events.add(clientName+'cancelProperty',detail=>{if(detail===true)invalidate();});
const snapshot=()=>eligible()&&(scope===null||scope===actor())?{state,scope,rows}:{state:'error',scope:null,rows:[]};
registerPropertyRead(rpcName+'getProperty',()=>JSON.stringify(snapshot().rows));
registerPropertyRead(rpcName+'propertyCatalog',()=>JSON.stringify(snapshot()));
