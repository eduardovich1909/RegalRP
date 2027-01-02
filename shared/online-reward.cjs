// Read-only server snapshot validation. This code never advances time locally.
const maxActive=10800000;
const validActor=n=>Number.isSafeInteger(n)&&n>0;
function validDay(value){
    if(typeof value!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(value))return false;
    const time=Date.parse(value+'T00:00:00Z');
    return Number.isFinite(time)&&new Date(time).toISOString().slice(0,10)===value;
}
function projectOnlineReward(raw,actor){
    if(!validActor(actor)||!raw||raw.uuid!==actor||!validDay(raw.rewardDay)||
        !Number.isSafeInteger(raw.activeMilliseconds)||raw.activeMilliseconds<0||raw.activeMilliseconds>maxActive||
        !['firstClaimed','secondClaimed','active','enabled'].every(k=>typeof raw[k]==='boolean')||
        typeof raw.resetUtc!=='string'||!/^\d{4}-\d{2}-\d{2}T.+(?:Z|[+-]\d{2}:\d{2})$/i.test(raw.resetUtc)||
        !Number.isFinite(Date.parse(raw.resetUtc)))return null;
    return {uuid:actor,rewardDay:raw.rewardDay,activeMilliseconds:raw.activeMilliseconds,
        firstClaimed:raw.firstClaimed,secondClaimed:raw.secondClaimed,active:raw.active,enabled:raw.enabled,resetUtc:raw.resetUtc};
}
function onlineRewardRows(state){
    if(!state?.enabled)return [];
    const minutes=Math.floor(state.activeMilliseconds/60000);
    return [{goal:120,amount:150,claimed:state.firstClaimed},{goal:180,amount:250,claimed:state.secondClaimed}]
        .map(row=>({...row,minutes:Math.min(row.goal,minutes),fraction:Math.min(1,state.activeMilliseconds/(row.goal*60000))}));
}
function rewardResetLabel(state){
    if(!state||!Number.isFinite(Date.parse(state.resetUtc)))return '';
    try{const reset=new Intl.DateTimeFormat('ru-RU',{hour:'2-digit',minute:'2-digit',hour12:false,timeZone:'Europe/Moscow'}).format(new Date(state.resetUtc));return reset+' МСК';}catch{return '';}
}
module.exports={validActor,projectOnlineReward,onlineRewardRows,rewardResetLabel};
