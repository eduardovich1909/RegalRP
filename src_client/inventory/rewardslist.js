// Only authenticated spawn identity can populate this read cache. Calendar
// claims still go to the server and are revalidated against live eligibility.
let calendarOpen=false, calendarCache=null, calendarPending=null, calendarCounter=0;
let calendarLastAttempt=-Infinity, calendarPublishedReady=false;
const calendarActor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:0;
const calendarActive=()=>global.loggedin&&global.binderFunctions.CharacterMenuActive?.();
const calendarFresh=()=>calendarCache?.actor===calendarActor()&&Date.now()<calendarCache.expires;
const calendarRequestId=()=>calendarCounter=calendarCounter>=2147483647?1:calendarCounter+1;
function calendarPublish(){
    if(!calendarOpen || !calendarActive())return;
    calendarPublishedReady=Boolean(calendarFresh());
    const snapshot=calendarPublishedReady?{state:'ready',actor:calendarCache.actor,rows:calendarCache.rows}:{state:'unavailable',actor:calendarActor(),rows:[]};
    mp.gui.emmit(`window.listernEvent('rewardList.day.init', ${JSON.stringify(JSON.stringify(snapshot))});`);
}
function calendarRequest(){
    const actor=calendarActor(),now=Date.now();
    if(!actor||!global.loggedin||calendarPending||now-calendarLastAttempt<3000)return;
    if(calendarFresh()&&now-calendarCache.received<30000)return;
    calendarPending={actor,request:calendarRequestId(),started:now,claim:false};calendarLastAttempt=now;
    mp.events.callRemote('server.rl.day.load',actor,calendarPending.request);
}
function calendarReset(){
    calendarOpen=false;calendarCache=null;calendarPending=null;calendarLastAttempt=-Infinity;calendarPublishedReady=false;
}
gm.events.add('toslots',calendarReset);
gm.events.add('client.character.selection.accepted',calendarReset);
gm.events.add('client.regal.ui.prewarm',actor=>{if(actor===calendarActor())calendarRequest();});
gm.events.add('client.regal.rewards.prewarm',calendarRequest);
gm.events.add('client.rewardslist.day.load',()=>{
    if(!calendarActive())return;
    calendarOpen=true;calendarPublish();calendarRequest();
});
gm.events.add('client.rewardslist.day.close',()=>{calendarOpen=false;calendarPublishedReady=false;});
gm.events.add(global.renderName['1s'],()=>{
    if(calendarPending&&Date.now()-calendarPending.started>=8000){calendarPending=null;calendarCache=null;calendarPublish();}
    if(!calendarOpen)return;
    if(!calendarActive()){calendarOpen=false;return;}
    if(calendarPublishedReady&&!calendarFresh())calendarPublish();
    calendarRequest();
});
function calendarOwns(actor,request){return calendarPending!==null&&actor===calendarActor()&&actor===calendarPending.actor&&request===calendarPending.request;}
gm.events.add('client.rewardslist.day.error',(actor,request)=>{
    if(!calendarOwns(actor,request))return;
    calendarPending=null;calendarCache=null;calendarPublish();
});
gm.events.add('client.rewardslist.day.init',(json,actor,request,week,date,ttl)=>{
    if(!calendarOwns(actor,request))return;
    const started=calendarPending.started;calendarPending=null;
    try{
        const rows=JSON.parse(json);
        if(!Array.isArray(rows)||!Number.isInteger(week)||week<1||week>54||typeof date!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(date)||!Number.isInteger(ttl)||ttl<=0||ttl>90000)throw new Error('Invalid calendar scope');
        const slots=new Set();
        const awards=rows.filter(item=>{
            if(!Array.isArray(item)||!Number.isInteger(item[0])||item[0]<0||item[0]>7||slots.has(item[0])||!Number.isInteger(item[6])||item[6]<0||item[6]>4)return false;
            slots.add(item[0]);return true;
        }).map(item=>{
            const received=item[6]===1;
            return {day:item[0],status:item[6],time:item[7],date:item[8],required:item[9],
                desc:received?item[1]:null,type:received?item[2]:null,itemId:received?item[3]:null,data:received?item[4]:null,image:received?item[5]:null};
        });
        // Request start is conservative: transport time cannot extend a server day lease.
        calendarCache={actor,week,date,expires:started+ttl,received:Date.now(),rows:awards};
    }catch{calendarCache=null;}
    calendarPublish();
});
gm.events.add('client.rewardslist.day.take',slotId=>{
    if(!calendarOpen||!calendarActive()||!calendarFresh()||calendarPending?.claim||!Number.isInteger(slotId)||!calendarCache.rows.some(row=>row.day===slotId&&row.status===2)||!global.antiFlood('rl_day',250))return;
    const actor=calendarActor(),request=calendarRequestId();
    calendarPending={actor,request,started:Date.now(),claim:true};
    mp.events.callRemote('server.rl.day.take',slotId,actor,calendarCache.week,calendarCache.date,request);
});

//Донат

gm.events.add('client.rewardslist.donate.load', () => {
    mp.events.callRemote("server.rl.donate.load");
});

gm.events.add('client.rewardslist.donate.init', (json) => {

    json = JSON.parse(json);

    let awards = [];

    json.forEach((item) => {
        awards.push({
            index: item[0],
            //title: item[1],
            desc: item[1],
            type: item[2],
            itemId: item[3],
            data: item[4],
            image: item[5],
            status: item[6],
            donate: item[7],
            maxDonate: item[8],
        })
    })

    mp.gui.emmit(`window.listernEvent ('rewardList.donate.init', '${JSON.stringify(awards)}');`);
});

gm.events.add('client.rewardslist.donate.take', (slotId) => {
    if (!global.antiFlood("rl_donate", 250))
        return true;

    mp.events.callRemote("server.rl.donate.take", slotId);
});