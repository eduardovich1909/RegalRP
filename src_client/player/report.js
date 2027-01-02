global.reportactive=false;
let counter=0,pending=null,open=false,actorScope=null,lastRequest=-Infinity,staffSnapshot=null,cached=null;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
function publish(snapshot){mp.gui.emmit(`window.listernEvent('regal.reports.result',${JSON.stringify(JSON.stringify(snapshot))});`);}
function close(){open=false;pending=null;actorScope=null;lastRequest=-Infinity;staffSnapshot=null;cached=null;publish({state:'unavailable',actor:null});}
function load(){
    const uuid=actor(),now=Date.now();
    if(!active()||uuid===null||uuid!==actorScope||pending||now-lastRequest<4000)return;
    lastRequest=now;counter=counter>=2147483647?1:counter+1;
    pending={actor:uuid,request:counter,started:now};
    mp.events.callRemote('server.regal.reports.load',uuid,counter);
}
function prepare(){
    if(!active()||actor()===null)return false;
    if(actorScope!==actor()){close();actorScope=actor();}
    return true;
}
// F2 menu entry warms the latest authorized snapshot. No staff report data
// is pushed to CEF before the report page actually opens.
gm.events.add('client.regal.reports.prewarm',()=>{if(prepare())load();});
gm.events.add('client.regal.reports.load',()=>{
    if(!prepare())return;
    open=true;
    if(cached?.actor===actorScope&&Date.now()<cached.expires){publish(cached.snapshot);return;}
    load();
});
gm.events.add('client.regal.reports.close',()=>{open=false;});
gm.events.add('client.regal.reports.invalidate',()=>{pending=null;cached=null;staffSnapshot=null;if(open)publish({state:'unavailable',actor:actorScope});});
gm.events.add('client.character.selection.accepted',close);
gm.events.add('toslots',close);
gm.events.add('client.regal.profile.scope',scope=>{if(scope!==actor())close();});
gm.events.add('client.regal.reports.result',(uuid,request,raw)=>{
    if(!active()||uuid!==actor()||uuid!==actorScope||pending?.request!==request)return;
    const started=pending.started;pending=null;
    try{
        if(Date.now()-started>=8000)throw Error("expired report snapshot");
        const rows=JSON.parse(raw);
        const rowId=r=>r&&Number.isSafeInteger(r.id)&&r.id>0&&typeof r.question==='string'&&typeof r.opened==='string';
        if(typeof rows.staff!=='boolean'||!Array.isArray(rows.own)||rows.own.length>10||!rows.own.every(r=>rowId(r)&&typeof r.closed==='boolean'&&(r.answer===null||typeof r.answer==='string'))||
            (rows.staff?(!Array.isArray(rows.queue)||rows.queue.length>250||!rows.queue.every(r=>rowId(r)&&typeof r.author==='string'&&typeof r.owner==='string'&&['claimed','mine','teleport','spectate'].every(k=>typeof r[k]==='boolean'))):rows.queue!==null))throw Error('report shape');
        staffSnapshot=rows.staff?{actor:uuid,queue:rows.queue,expires:started+8000}:null;
        const snapshot={state:'ready',actor:uuid,staff:rows.staff,own:rows.own,queue:rows.staff?rows.queue:[]};
        cached={actor:uuid,expires:started+8000,snapshot};
        if(open)publish(snapshot);
    }catch{staffSnapshot=null;cached=null;if(open)publish({state:'unavailable',actor:uuid});}
});
gm.events.add(global.renderName['1s'],()=>{
    if(actorScope===null)return;
    if(!active()||actorScope!==actor()){close();return;}
    if(cached&&Date.now()>=cached.expires){cached=null;staffSnapshot=null;if(open)publish({state:'unavailable',actor:actorScope});}
    if(pending&&Date.now()-pending.started>=8000){pending=null;cached=null;staffSnapshot=null;if(open)publish({state:'unavailable',actor:actorScope});}
    if(open&&Date.now()-lastRequest>=5000)load();
});
gm.events.add('client.regal.reports.create',text=>{
    if(!open||!active()||actorScope!==actor()||typeof text!=='string'||text.trim().length<6||text.length>150)return;
    mp.events.callRemote('sendReportFromClient',text.trim());
});
gm.events.add('client.regal.reports.action',(id,action,answer='')=>{
    if(!open||!active()||actorScope!==actor()||!Number.isSafeInteger(id)||id<=0||
        !['claim','release','reply','tp','sp'].includes(action)||typeof answer!=='string'||answer.length>299)return;
    const row=staffSnapshot?.actor===actorScope&&Date.now()<staffSnapshot.expires?staffSnapshot.queue.find(r=>r.id===id):null;
    if(!row||(action==='claim'?row.claimed:!row.mine)||action==='tp'&&!row.teleport||action==='sp'&&!row.spectate)return;
    mp.events.callRemote('server.regal.reports.action',actorScope,id,action,answer);
});
// Legacy F6 callback cannot open a duplicated staff report interface.
global.binderFunctions.o_reports=()=>global.binderFunctions.CharacterMenuOpen?.('Reports');
global.binderFunctions.c_reports=()=>{if(global.reportactive){global.reportactive=false;global.menuClose();mp.gui.cursor.visible=false;}};
gm.events.add('exitreport',()=>global.binderFunctions.c_reports());
gm.events.add('f10report',()=>{global.closeHelpMenu();global.binderFunctions.CharacterMenuOpen?.('Reports');});
