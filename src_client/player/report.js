global.reportactive=false;
let counter=0,pending=null,open=false,actorScope=null,lastRequest=-Infinity;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const active=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
function publish(snapshot){mp.gui.emmit(`window.listernEvent('regal.reports.result',${JSON.stringify(JSON.stringify(snapshot))});`);}
function close(){open=false;pending=null;actorScope=null;lastRequest=-Infinity;publish({state:'unavailable',actor:null});}
function load(){
    const uuid=actor(),now=Date.now();
    if(!open||!active()||uuid===null||uuid!==actorScope||pending||now-lastRequest<1000)return;
    lastRequest=now;counter=counter>=2147483647?1:counter+1;
    pending={actor:uuid,request:counter,started:now};
    mp.events.callRemote('server.regal.reports.load',uuid,counter);
}
gm.events.add('client.regal.reports.load',()=>{
    if(!active()||actor()===null)return;
    if(!open||actorScope!==actor()){close();open=true;actorScope=actor();}
    load();
});
gm.events.add('client.regal.reports.close',close);
gm.events.add('client.regal.reports.invalidate',()=>{if(open){pending=null;publish({state:'unavailable',actor:actorScope});lastRequest=-Infinity;load();}});
gm.events.add('client.character.selection.accepted',close);
gm.events.add('toslots',close);
gm.events.add('client.regal.profile.scope',scope=>{if(scope!==actor())close();});
gm.events.add('client.regal.reports.result',(uuid,request,raw)=>{
    if(!open||!active()||uuid!==actor()||uuid!==actorScope||pending?.request!==request)return;
    pending=null;
    try{
        const rows=JSON.parse(raw);
        if(typeof rows.staff!=='boolean'||!Array.isArray(rows.own)||rows.own.length>10||
            (rows.staff?(!Array.isArray(rows.queue)||rows.queue.length>250):rows.queue!==null))throw Error('report shape');
        publish({state:'ready',actor:uuid,staff:rows.staff,own:rows.own,queue:rows.staff?rows.queue:[]});
    }catch{publish({state:'unavailable',actor:uuid});}
});
gm.events.add(global.renderName['1s'],()=>{
    if(!open)return;
    if(!active()||actorScope!==actor()){close();return;}
    if(pending&&Date.now()-pending.started>=8000){pending=null;publish({state:'unavailable',actor:actorScope});}
    if(Date.now()-lastRequest>=5000)load();
});
gm.events.add('client.regal.reports.create',text=>{
    if(!open||!active()||actorScope!==actor()||typeof text!=='string'||text.trim().length<6||text.length>150)return;
    mp.events.callRemote('sendReportFromClient',text.trim());
});
gm.events.add('client.regal.reports.action',(id,action,answer='')=>{
    if(!open||!active()||actorScope!==actor()||!Number.isSafeInteger(id)||id<=0||
        !['claim','release','reply','tp','sp'].includes(action)||typeof answer!=='string'||answer.length>299)return;
    mp.events.callRemote('server.regal.reports.action',actorScope,id,action,answer);
});
// Legacy F6 callback cannot open a duplicated staff report interface.
global.binderFunctions.o_reports=()=>global.binderFunctions.CharacterMenuOpen?.('Reports');
global.binderFunctions.c_reports=()=>{if(global.reportactive){global.reportactive=false;global.menuClose();mp.gui.cursor.visible=false;}};
gm.events.add('exitreport',()=>global.binderFunctions.c_reports());
gm.events.add('f10report',()=>{global.closeHelpMenu();global.binderFunctions.CharacterMenuOpen?.('Reports');});
