// Independent scoped snapshot and claim bridge; F2 retains the only router/focus owner.
const prefix = 'client.battlepass.f2.';
let counter=0, pending=null, timer=null;
let state='loading', scope=null, data=null, token=null, outcome='';
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
const validActor=x=>Number.isSafeInteger(x)&&x>0&&x<=2147483647;
const validToken=x=>typeof x==='string'&&/^[0-9a-f]{32}$/.test(x);
const publish=()=>mp.gui.emmit("window.listernEvent('battlePassF2Snapshot');");
function clear(){if(timer!==null)clearTimeout(timer);timer=null;pending=null;}
function reset(next='loading'){clear();state=next;scope=null;data=null;token=null;outcome='';}
function matches(request){return pending!==null&&pending.request===request;}
function error(request){if(!matches(request))return;reset(active()?'error':'loading');if(active())publish();}
function start(actor,kind){
    reset();counter=counter>=2147483647?1:counter+1;
    const request=counter;pending={request,actor,kind};
    timer=setTimeout(()=>error(request),8000);return request;
}
gm.events.add(prefix+'load',actor=>{
    if(!active()||!validActor(actor)||pending!==null)return;
    mp.events.callRemote('server.battlepass.f2.load',start(actor,'load'),actor);
});
gm.events.add(prefix+'claim',(actor,season,id,premium)=>{
    if(!active()||pending!==null||state!=='ready'||scope!==actor||!validActor(actor)||
        !validToken(token)||data?.Season!==season||!Number.isSafeInteger(id)||id<0||id>=data.Level||
        typeof premium!=='boolean'||premium&&data.IsPremium!==true)return;
    const rows=premium?data.Premium:data.Free;
    const reward=Array.isArray(rows)?rows.find(r=>r?.Id===id):null;
    if(!reward||!Number.isInteger(reward.Type)||reward.Type<0||reward.Type>3||reward.Claimed!==false)return;
    const grantToken=token, request=start(actor,'claim');
    Object.assign(pending,{season,id,premium});
    mp.events.callRemote('server.battlepass.f2.claim',request,actor,season,grantToken,id,premium);
});
gm.events.add(prefix+'result',(request,actor,raw,nextToken,result='')=>{
    if(!matches(request))return;
    if(!active()){reset();return;}
    try{
        if(actor!==pending.actor||!validActor(actor)||typeof raw!=='string'||!validToken(nextToken))throw Error('wrong scope');
        const parsed=JSON.parse(raw);if(!parsed||parsed.Actor!==actor)throw Error('wrong snapshot actor');
        if(pending.kind==='claim'){
            if(parsed.Season!==pending.season||!['applied','already','rejected'].includes(result))throw Error('wrong outcome');
            const rows=pending.premium?parsed.Premium:parsed.Free;
            if(result!=='rejected'&&(!Array.isArray(rows)||!rows.some(r=>r?.Id===pending.id&&r.Claimed===true)))throw Error('missing committed receipt');
        }else if(result!=='')throw Error('wrong outcome');
        reset('ready');scope=actor;data=parsed;token=nextToken;outcome=result;publish();
    }catch{error(request);}
});
gm.events.add(prefix+'closed',(request,actor)=>{
    if(!matches(request))return;
    if(!active()){reset();return;}
    if(actor!==pending.actor||pending.kind!=='load'){error(request);return;}
    reset('closed');scope=actor;publish();
});
gm.events.add(prefix+'error',error);
gm.events.add(prefix+'cancel',()=>reset());
rpc.register('rpc.battlepass.f2.snapshot',()=>JSON.stringify(active()?{state,scope,data,outcome}:{state:'loading',scope:null,data:null,outcome:''}));
