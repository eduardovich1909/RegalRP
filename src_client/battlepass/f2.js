// Independent view snapshot: F2 retains the only router/focus owner.
const prefix = 'client.battlepass.f2.';
let counter=0, pending=null, timer=null;
let state='loading', scope=null, data=null;
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
const validActor=x=>Number.isSafeInteger(x)&&x>0&&x<=2147483647;
const publish=()=>mp.gui.emmit("window.listernEvent('battlePassF2Snapshot');");
function clear(){if(timer!==null)clearTimeout(timer);timer=null;pending=null;}
function reset(next='loading'){clear();state=next;scope=null;data=null;}
function matches(request){return pending!==null&&pending.request===request;}
function error(request){if(!matches(request))return;reset(active()?'error':'loading');if(active())publish();}
gm.events.add(prefix+'load',actor=>{
    if(!active()||!validActor(actor))return;
    reset();counter=counter>=2147483647?1:counter+1;
    const request=counter;pending={request,actor};
    timer=setTimeout(()=>error(request),8000);
    mp.events.callRemote('server.battlepass.f2.load',request,actor);
});
gm.events.add(prefix+'result',(request,actor,raw)=>{
    if(!matches(request))return;
    if(!active()){reset();return;}
    try{
        if(actor!==pending.actor||!validActor(actor)||typeof raw!=='string')throw Error('wrong scope');
        const parsed=JSON.parse(raw);if(!parsed||parsed.Actor!==actor)throw Error('wrong snapshot actor');
        reset('ready');scope=actor;data=parsed;publish();
    }catch{error(request);}
});
gm.events.add(prefix+'closed',(request,actor)=>{
    if(!matches(request))return;
    if(!active()){reset();return;}
    if(actor!==pending.actor){error(request);return;}
    reset('closed');scope=actor;publish();
});
gm.events.add(prefix+'error',error);
gm.events.add(prefix+'cancel',()=>reset());
rpc.register('rpc.battlepass.f2.snapshot',()=>JSON.stringify(active()?{state,scope,data}:{state:'loading',scope:null,data:null}));
