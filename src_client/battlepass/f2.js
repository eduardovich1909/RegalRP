// A read-only spawn/F2-entry cache; claim capability is obtained only by an
// explicitly opened BP page. The native actor comes from authenticated stats.
const prefix='client.battlepass.f2.';
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
const validActor=x=>Number.isSafeInteger(x)&&x>0&&x<=2147483647;
const actor=()=>validActor(global.regalUiActor)?global.regalUiActor:null;
const validToken=x=>typeof x==='string'&&/^[0-9a-f]{32}$/.test(x);
let counter=0, cache=null, prewarm=null, pending=null, open=false, token=null, outcome='';
let lastRead=-Infinity,lastLoad=-Infinity;
const next=()=>counter=counter>=2147483647?1:counter+1;
const fresh=()=>cache!==null&&cache.actor===actor()&&Date.now()<cache.expires;
const publish=()=>{if(open&&active())mp.gui.emmit("window.listernEvent('battlePassF2Snapshot');");};
const clearToken=()=>{token=null;outcome='';};
function close(){if(pending?.kind==='claim')cache=null;pending=null;open=false;clearToken();}
function reset(){close();cache=null;prewarm=null;lastRead=lastLoad=-Infinity;}
function snapshot(){
    const visible=open&&active()&&actor()!==null;
    if(!visible||!fresh())return {state:'error',scope:null,data:null,outcome:'',busy:visible&&pending!==null,claimable:false};
    return {state:cache.state,scope:cache.actor,data:cache.data,outcome,busy:pending!==null,
        claimable:cache.state==='ready'&&pending===null&&token!==null&&Date.now()<token.expires};
}
function store(scope,state,data,started){cache={actor:scope,state,data,received:Date.now(),expires:started+40000};}
function parse(raw,scope){if(typeof raw!=='string')throw Error('wrong snapshot');const parsed=JSON.parse(raw);if(!parsed||parsed.Actor!==scope)throw Error('wrong actor');return parsed;}
function readWarm(){
    const scope=actor(),now=Date.now();
    if(!scope||!global.loggedin||prewarm||pending||now-lastRead<3000||fresh()&&now-cache.received<30000)return;
    lastRead=now;prewarm={actor:scope,request:next(),started:now};
    mp.events.callRemote('server.battlepass.f2.prewarm',prewarm.request,scope);
}
function warmOwns(request,scope){return prewarm!==null&&prewarm.request===request&&prewarm.actor===scope&&scope===actor();}
function warmResult(request,scope,raw,state='ready'){
    if(!warmOwns(request,scope))return;
    const started=prewarm.started;prewarm=null;
    if(pending||token!==null)return; // A page authorization supersedes a background read.
    try{store(scope,state,state==='closed'?null:parse(raw,scope),started);}catch{cache=null;}
    publish();
}
gm.events.add('client.regal.ui.prewarm',scope=>{if(scope===actor())readWarm();});
gm.events.add('client.regal.battlepass.prewarm',readWarm);
gm.events.add('client.character.selection.accepted',reset);
gm.events.add('client.regal.profile.scope',scope=>{if(scope!==actor())reset();});
gm.events.add('toslots',reset);
gm.events.add(prefix+'prewarm.result',(request,scope,raw)=>warmResult(request,scope,raw));
gm.events.add(prefix+'prewarm.closed',(request,scope)=>warmResult(request,scope,null,'closed'));
gm.events.add(prefix+'prewarm.error',(request,scope)=>{if(warmOwns(request,scope))prewarm=null;});
function start(scope,kind){
    clearToken();prewarm=null;const request=next();pending={request,actor:scope,kind,started:Date.now()};return request;
}
function owns(request){return pending!==null&&pending.request===request&&pending.actor===actor();}
function error(request){if(!owns(request))return;pending=null;cache=null;clearToken();publish();}
gm.events.add(prefix+'load',scope=>{
    if(!active()||!validActor(scope)||scope!==actor())return;
    open=true;
    if(pending){publish();return;}
    if(fresh()&&token!==null&&Date.now()<token.expires&&Date.now()-cache.received<30000){publish();return;}
    const now=Date.now();if(now-lastLoad<600){publish();return;}
    lastLoad=now;mp.events.callRemote('server.battlepass.f2.load',start(scope,'load'),scope);publish();
});
gm.events.add(prefix+'claim',(scope,season,id,premium)=>{
    const view=snapshot(),data=view.data;
    if(!view.claimable||scope!==view.scope||!validToken(token?.value)||data?.Season!==season||
        !Number.isSafeInteger(id)||id<0||id>=data.Level||typeof premium!=='boolean'||premium&&data.IsPremium!==true)return;
    const rows=premium?data.Premium:data.Free;
    const reward=Array.isArray(rows)?rows.find(r=>r?.Id===id):null;
    if(!reward||!Number.isInteger(reward.Type)||reward.Type<0||reward.Type>3||reward.Claimed!==false)return;
    const grantToken=token.value,request=start(scope,'claim');Object.assign(pending,{season,id,premium});
    mp.events.callRemote('server.battlepass.f2.claim',request,scope,season,grantToken,id,premium);publish();
});
gm.events.add(prefix+'result',(request,scope,raw,nextToken,result='')=>{
    if(!owns(request))return;
    if(!open||!active()){close();return;}
    try{
        if(scope!==pending.actor||!validToken(nextToken))throw Error('wrong scope');
        const parsed=parse(raw,scope),started=pending.started;
        if(pending.kind==='claim'){
            if(parsed.Season!==pending.season||!['applied','already','rejected'].includes(result))throw Error('wrong outcome');
            const rows=pending.premium?parsed.Premium:parsed.Free;
            if(result!=='rejected'&&(!Array.isArray(rows)||!rows.some(r=>r?.Id===pending.id&&r.Claimed===true)))throw Error('missing committed receipt');
        }else if(result!=='')throw Error('wrong outcome');
        pending=null;store(scope,'ready',parsed,started);token={value:nextToken,expires:started+40000};outcome=result;publish();
    }catch{error(request);}
});
gm.events.add(prefix+'closed',(request,scope)=>{
    if(!owns(request))return;
    if(!open||!active()){close();return;}
    if(scope!==pending.actor||pending.kind!=='load'){error(request);return;}
    store(scope,'closed',null,pending.started);pending=null;clearToken();publish();
});
gm.events.add(prefix+'error',error);
gm.events.add(prefix+'cancel',close);
gm.events.add(global.renderName['1s'],()=>{
    if(prewarm&&Date.now()-prewarm.started>=8000)prewarm=null;
    if(!open)return;
    if(!active()){close();return;}
    if(pending&&Date.now()-pending.started>=8000)error(pending.request);
    if(cache&&!fresh()){cache=null;clearToken();publish();}
});
rpc.register('rpc.battlepass.f2.snapshot',()=>JSON.stringify(snapshot()));
