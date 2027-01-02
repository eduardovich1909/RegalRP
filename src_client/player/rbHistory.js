// RB history is account-owned but leased to the exact authenticated character.
// This read-only bridge accepts no account/login input and does not mutate money.
const rbHistoryActor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const rbHistoryActive=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.()===true;
const rbDir=d=>d===1||d===-1;
const rbCursor=c=>typeof c==='string'&&(c===''||/^[1-9]\d{0,18}$/.test(c));
const rbQuery=q=>typeof q==='string'&&q.length<=64&&!/[\x00-\x1f\x7f-\x9f]/.test(q);
const rbConsumer=n=>Number.isSafeInteger(n)&&n>0&&n<=2147483647;
let rbCounter=0,rbLeaseActor=null,rbHistoryOpen=false,rbCacheEpoch=0,rbBalance=null;
const rbPanel=()=>({cache:null,pending:null,queued:null,lastSent:-Infinity});
let rbPanels={1:rbPanel(),'-1':rbPanel()};
function rbHistoryReset(){rbLeaseActor=null;rbHistoryOpen=false;rbCacheEpoch++;rbBalance=null;rbPanels={1:rbPanel(),'-1':rbPanel()};}
function rbScope(){const actor=rbHistoryActor();if(!global.loggedin||actor===null){rbHistoryReset();return null;}if(rbLeaseActor!==actor){rbHistoryReset();rbLeaseActor=actor;}return actor;}
function rbPublish(job,state,page=null){
    if(!job.consumer||!rbHistoryOpen||!rbHistoryActive()||rbScope()!==job.actor)return;
    const data=JSON.stringify([job.actor,job.direction,job.consumer,state,page]);
    mp.gui.emmit(`window.listernEvent('regal.rbHistory.result',...${data});`);
}
function rbValidPage(raw){
    if(typeof raw!=='string'||raw.length>32000)throw Error('history payload');
    const page=JSON.parse(raw);
    if(!page||!Number.isSafeInteger(page.Balance)||page.Balance<-2147483648||page.Balance>2147483647||!Array.isArray(page.Rows)||page.Rows.length>40||(page.Next!==null&&!rbCursor(page.Next)))throw Error('history page');
    const seen=new Set(),rows=page.Rows.map(r=>{
        if(!r||!rbCursor(r.Id)||!r.Id||seen.has(r.Id)||typeof r.Date!=='string'||!/^\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}:\d{2}$/.test(r.Date)||
            !Number.isSafeInteger(r.Amount)||r.Amount<=0||r.Amount>4294967295||typeof r.Reason!=='string'||r.Reason.length<1||r.Reason.length>100||/[\x00-\x1f\x7f-\x9f]/.test(r.Reason))throw Error('history row');
        seen.add(r.Id);return {Id:r.Id,Date:r.Date,Amount:r.Amount,Reason:r.Reason};
    });
    if(page.Next!==null&&(rows.length!==40||rows.at(-1)?.Id!==page.Next))throw Error('history cursor');
    return {Rows:rows,Next:page.Next,Balance:page.Balance};
}
function rbSchedule(panel,job){
    const now=Date.now();
    if(now-panel.lastSent<550){panel.queued=job;return;}
    rbCounter=rbCounter>=2147483647?1:rbCounter+1;
    panel.queued=null;panel.lastSent=now;panel.pending={...job,request:rbCounter,started:now};
    mp.events.callRemote('server.regal.rbHistory.load',rbCounter,job.actor,job.direction,job.query,job.cursor);
}
function rbFetch(actor,direction,query,cursor,consumer=0){
    if(rbScope()!==actor||!rbDir(direction)||!rbQuery(query)||!rbCursor(cursor))return;
    const panel=rbPanels[direction],job={actor,direction,query,cursor,consumer,epoch:rbCacheEpoch};
    const initial=!query&&!cursor;
    const cache=panel.cache;
    if(initial&&cache&&Date.now()-cache.saved<30000){if(consumer)rbPublish(job,'ready',cache.page);return;}
    if(panel.pending?.epoch===rbCacheEpoch&&panel.pending?.query===query&&panel.pending?.cursor===cursor){if(consumer)panel.pending.consumer=consumer;return;}
    if(panel.queued?.epoch===rbCacheEpoch&&panel.queued?.query===query&&panel.queued?.cursor===cursor){if(consumer)panel.queued.consumer=consumer;return;}
    if(!consumer&&(panel.pending||panel.queued))return; // prewarm never steals a live search
    panel.pending=null;rbSchedule(panel,job);
}
function rbPrewarm(actor=rbScope()){
    if(actor===null||actor!==rbScope())return;
    rbFetch(actor,1,'','');rbFetch(actor,-1,'','');
}
function rbReply(request,actor,direction,raw,failed=false){
    if(rbScope()!==actor||!rbDir(direction))return;
    const panel=rbPanels[direction],job=panel.pending;
    if(!job||job.request!==request||job.actor!==actor)return;
    panel.pending=null;
    if(failed||Date.now()-job.started>8000){rbPublish(job,'error');return;}
    try{
        const page=rbValidPage(raw);
        if(!job.query&&!job.cursor&&job.epoch===rbCacheEpoch)panel.cache={page,saved:Date.now()};
        rbPublish(job,'ready',page);
    }catch{rbPublish(job,'error');}
}
gm.events.add('client.regal.ui.prewarm',rbPrewarm);
gm.events.add('client.accountStore.Redbucks',value=>{
    if(rbScope()===null||!Number.isSafeInteger(value)||value<0)return;
    if(rbBalance!==value){rbCacheEpoch++;for(const panel of Object.values(rbPanels))panel.cache=null;}
    rbBalance=value;
});
gm.events.add('client.character.selection.accepted',rbHistoryReset);
gm.events.add('toslots',rbHistoryReset);
gm.events.add('client.regal.profile.scope',actor=>{if(actor!==rbHistoryActor())rbHistoryReset();});
gm.events.add('client.regal.rbHistory.load',(actor,direction,query,cursor,consumer)=>{
    if(!rbHistoryActive()||rbScope()!==actor||!rbConsumer(consumer)||!rbDir(direction)||!rbQuery(query)||!rbCursor(cursor))return;
    rbHistoryOpen=true;rbFetch(actor,direction,query,cursor,consumer);
});
gm.events.add('client.regal.rbHistory.close',()=>{
    rbHistoryOpen=false;
    for(const direction of [1,-1]){
        const panel=rbPanels[direction];
        if(panel.pending){if(panel.pending.query||panel.pending.cursor)panel.pending=null;else panel.pending.consumer=0;}
        if(panel.queued){if(panel.queued.query||panel.queued.cursor)panel.queued=null;else panel.queued.consumer=0;}
    }
});
gm.events.add('client.regal.rbHistory.result',(request,actor,direction,raw)=>rbReply(request,actor,direction,raw));
gm.events.add('client.regal.rbHistory.error',(request,actor,direction)=>rbReply(request,actor,direction,null,true));
gm.events.add(global.renderName['1s'],()=>{
    const actor=rbScope();if(actor===null)return;
    if(rbHistoryOpen&&!rbHistoryActive())rbHistoryOpen=false;
    for(const direction of [1,-1]){
        const panel=rbPanels[direction];
        if(panel.pending&&Date.now()-panel.pending.started>=8000)rbReply(panel.pending.request,actor,direction,null,true);
        if(panel.queued&&Date.now()-panel.lastSent>=550)rbSchedule(panel,panel.queued);
    }
    for(const direction of [1,-1]){const panel=rbPanels[direction];if(!panel.cache&&!panel.pending&&!panel.queued&&Date.now()-panel.lastSent>=60000)rbFetch(actor,direction,'','');}
});
