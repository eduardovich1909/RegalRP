// The F6 screen is opened only by an authorized server snapshot for the current actor.
let pending = null, snapshot = null, opened = false, action = null, sequence = 0;
const actor = () => Number.isSafeInteger(global.regalUiActor) && global.regalUiActor > 0 ? global.regalUiActor : null;
const allowed = () => global.loggedin && global.isAdmin === true && actor() !== null;
const requestId = () => Date.now().toString(16).padStart(12,'0') + (++sequence).toString(16).padStart(8,'0') + Math.floor(Math.random()*0xffffffffffff).toString(16).padStart(12,'0');
const emit = (name,data) => mp.gui.emmit(`window.${name}?.(${JSON.stringify(JSON.stringify(data))})`);
const reset = (restore = false) => {
    const wasOpen = opened;
    pending = null; snapshot = null; opened = false; action = null;
    if(wasOpen)emit('regalAdminSnapshot',null);
    if (wasOpen && restore) {
        mp.gui.emmit('window.router.setHud()');
        global.menuClose();
    }
};
const ask = refresh => {
    if (!allowed() || pending || action || (!opened && global.menuCheck())) return;
    const request = requestId();
    pending = {request, actor:actor(), refresh};
    mp.events.callRemote('server.regal.admin.snapshot', request);
    setTimeout(() => {
        if (pending?.request !== request) return;
        pending = null;
        if (opened) emit('regalAdminRefreshError',{message:'Сервер не ответил. Обновите список.'});
    },10000);
};
global.binderFunctions.RegalAdminOpen = () => {
    if (opened) {reset(true);return;}
    if (!allowed() || global.chatActive || global.editing || global.isDeath || global.cuffed || global.menuCheck()) return;
    ask(false);
};
global.binderFunctions.RegalAdminClose = () => {
    if (!opened && !pending) return false;
    const wasOpen=opened;
    reset(wasOpen);return wasOpen;
};
gm.events.add('client.regal.admin.snapshot', json => {
    let data;try {data=JSON.parse(json);}catch{return;}
    if (!pending || data?.request !== pending.request) return;
    const expected=pending;pending=null;
    if (!allowed() || actor() !== expected.actor || (!opened&&global.menuCheck())) return;
    if(data.code !== 'ready' || data.actor?.uuid !== expected.actor || !Number.isInteger(data.actor?.rank) || data.actor.rank<=0 || typeof data.scope!=='string'||!data.scope) {
        if(opened)reset(true);return;
    }
    snapshot=data;action=null;
    if(!opened){
        opened=true;global.menuOpen();
        mp.gui.emmit(`window.router.setView("PlayerRegalAdmin",${JSON.stringify(data)})`);
    }else emit('regalAdminSnapshot',data);
});
gm.events.add('client.regal.admin.refresh',()=>{if(opened)ask(true);});
gm.events.add('client.regal.admin.close',()=>reset(true));
gm.events.add('client.regal.admin.submit',(request,scope,actionId,targetKey,argsJson,confirmationToken)=>{
    if (!opened||!allowed()||actor()!==snapshot?.actor?.uuid||pending||action||scope!==snapshot.scope) return;
    if (typeof request!=='string'||request.length!==32||typeof actionId!=='string'||typeof targetKey!=='string'||typeof argsJson!=='string'||argsJson.length>2048||typeof confirmationToken!=='string') return;
    const rows=[...(snapshot.players||[]),...(snapshot.staff||[]),...(snapshot.vehicles||[])];
    const target=rows.find(row=>row.key===targetKey);
    if (targetKey ? !target?.actions?.includes(actionId) : !snapshot.actions?.includes(actionId)) return;
    action={request,scope,actionId};
    mp.events.callRemote('server.regal.admin.action',request,scope,actionId,targetKey,argsJson,confirmationToken);
    setTimeout(()=>{
        if(action?.request!==request)return;
        action=null;snapshot=null;
        emit('regalAdminResult',{request,scope,actionId,code:'rejected',requiresRefresh:true,message:'Ответ не получен. Не повторяйте действие до обновления данных.'});
    },10000);
});
gm.events.add('client.regal.admin.result',json=>{
    let data;try{data=JSON.parse(json);}catch{return;}
    if (!opened||!allowed()||actor()!==snapshot?.actor?.uuid||!action||data.request!==action.request||data.scope!==action.scope||data.actionId!==action.actionId)return;
    action=null;emit('regalAdminResult',data);
});
for(const event of ['client.character.selection.accepted','toslots','client:OnSelectCharacterv2','client:OnCreateCharacterv2']) gm.events.add(event,()=>reset(false));
gm.events.add(global.renderName['500ms'],()=>{
    if((opened||pending)&&(!allowed()||(snapshot&&actor()!==snapshot.actor.uuid)))reset(opened&&global.loggedin);
});
