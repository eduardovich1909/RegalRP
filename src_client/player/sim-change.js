// The paid SIM quote token is native-only. CEF sees the server's exact
// number and price, not the confirmation credential.
let modal=null,pending=null,quote=null,commit=null,uncertainActor=null,sequence=0;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true&&global.binderFunctions.StoreF2PopupActive?.()===true;
const idOk=s=>typeof s==='string'&&/^[a-f0-9]{32}$/.test(s);
const valid=(id,uuid)=>active()&&modal?.id===id&&modal?.actor===uuid&&actor()===uuid;
const emit=(m,state,extra={})=>{
    if(!m||!valid(m.id,m.actor))return;
    const payload={modal:m.id,actor:m.actor,state,...extra};
    mp.gui.emmit(`window.listernEvent('regal.simChange.state',${JSON.stringify(JSON.stringify(payload))});`);
};
const cancelToken=(token,uuid)=>{if(global.loggedin&&actor()===uuid&&idOk(token))mp.events.callRemote('server.donate.simChange.cancel',token,uuid);};
function cancel(){
    if(quote)cancelToken(quote.token,quote.actor);
    pending=null;quote=null;
}
function close(){cancel();modal=null;}
global.binderFunctions.SimChangeCancel=close;
function reset(){close();commit=null;uncertainActor=null;}
gm.events.add('client.regal.simChange.modal',(id,uuid,opened)=>{
    if(!idOk(id)||!Number.isSafeInteger(uuid)||uuid!==actor())return;
    if(opened===false){if(modal?.id===id&&modal.actor===uuid)close();return;}
    if(opened!==true||!active())return;
    close();modal={id,actor:uuid};
    if(commit?.actor===uuid)emit(modal,'pending');
    else if(uncertainActor===uuid)emit(modal,'uncertain');
});
gm.events.add('client.regal.simChange.cancel',(id,uuid)=>{
    if(valid(id,uuid)&&!commit){cancel();emit(modal,'idle');}
});
gm.events.add('client.regal.simChange.quote',(id,uuid,text)=>{
    if(!valid(id,uuid)||pending||commit||uncertainActor===uuid||
        typeof text!=='string'||!/^[1-9][0-9]{0,6}$/.test(text)||sequence>=2147483647)return;
    cancel();const number=Number(text),request=++sequence;
    pending={...modal,number,request,started:Date.now()};
    mp.events.callRemote('server.donate.simChange.quote',number,request,uuid);
    emit(modal,'loading',{number,request});
});
gm.events.add('client.donate.simChange.quote',(request,uuid,number,price,token,status)=>{
    const exact=pending&&pending.request===request&&pending.actor===uuid&&pending.number===number&&valid(pending.id,uuid);
    if(!exact){
        if(quote?.request===request&&quote.actor===uuid&&quote.number===number&&quote.token===token)return;
        cancelToken(token,uuid);return;
    }
    const expected=pending;pending=null;
    if(Date.now()-expected.started>=10000){cancelToken(token,uuid);emit(expected,'error');return;}
    if(status==='available'&&idOk(token)&&Number.isSafeInteger(price)&&price>0&&price<=2147483647){
        quote={...expected,token,price,expires:expected.started+25000};
        emit(expected,'available',{request,number,price});return;
    }
    cancelToken(token,uuid);
    emit(expected,status==='unavailable'?'unavailable':'error',{request,number});
});
gm.events.add('client.regal.simChange.confirm',(id,uuid,request,number)=>{
    if(!valid(id,uuid)||commit||uncertainActor===uuid||!quote||quote.id!==id||quote.actor!==uuid||
        quote.request!==request||quote.number!==number)return;
    if(Date.now()>=quote.expires){cancel();emit(modal,'expired');return;}
    const token=quote.token;
    commit={id,actor:uuid,request,number,started:Date.now()};quote=null;
    // Clear quote before the RPC. Repeated CEF clicks cannot replay it.
    mp.events.callRemote('server.donate.simChange.confirm',token,request,uuid);
    emit(modal,'pending',{request,number});
});
gm.events.add('client.donate.simChange.result',(request,uuid,number,status)=>{
    if(!commit||commit.request!==request||commit.actor!==uuid||commit.number!==number||actor()!==uuid)return;
    commit=null;
    if(!['applied','rejected','uncertain'].includes(status))status='uncertain';
    if(status==='uncertain')uncertainActor=uuid;
    if(modal?.actor===uuid)emit(modal,status,{request,number});
});
gm.events.add('client.donate.f2.cancel',close);
gm.events.add('client.donate.f2.popup',shown=>{if(shown!==true)close();});
gm.events.add('client.character.selection.accepted',reset);
gm.events.add('toslots',reset);
gm.events.add('client.regal.profile.scope',uuid=>{if(uuid!==actor())reset();});
gm.events.add(global.renderName['1s'],()=>{
    if(!global.loggedin||actor()===null){reset();return;}
    if(modal&&(!active()||modal.actor!==actor()))close();
    if(pending&&Date.now()-pending.started>=10000){const p=pending;pending=null;emit(p,'error');}
    if(quote&&Date.now()>=quote.expires){const q=quote;cancel();emit(q,'expired');}
    if(commit&&Date.now()-commit.started>=15000){
        uncertainActor=commit.actor;commit=null;
        if(modal?.actor===uncertainActor)emit(modal,'uncertain');
    }
});
