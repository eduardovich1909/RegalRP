'use strict';
// Strict display contract. Avoid JS coercion (null/"" must never become 0°C).
const id=v=>Number.isSafeInteger(v)&&v>=0&&v<=14;
const hour=v=>Number.isSafeInteger(v)&&v>=0&&v<=23;
const minute=v=>Number.isSafeInteger(v)&&v>=0&&v<=59;
const temperature=v=>Number.isFinite(v)&&v>=-100&&v<=100;
function date(value){
    if(typeof value!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(value))return false;
    const d=new Date(value+'T00:00:00Z');
    return Number.isFinite(d.getTime())&&d.toISOString().slice(0,10)===value;
}
function parse(raw){
    try{return typeof raw==='string'?JSON.parse(raw):raw;}catch{return null;}
}
function current(row){
    if(!row||!id(row.weatherId)||!hour(row.hour)||!(temperature(row.temp)||row.temp===null))return null;
    return {weatherId:row.weatherId,hour:row.hour,minute:minute(row.minute)?row.minute:null,temp:row.temp};
}
function snapshot(input){
    const data=parse(input);
    if(!data||data.version!==1||!Number.isSafeInteger(data.revision)||data.revision<=0||
        !Number.isSafeInteger(data.serverUnix)||!date(data.today)||typeof data.overrideActive!=='boolean'||
        !Array.isArray(data.slots)||data.slots.length>12||!Array.isArray(data.days)||data.days.length>7)return null;
    const now=current(data.current);
    if(!now||data.overrideActive&&now.temp!==null)return null;
    const slots=[];let lastStart=data.serverUnix;
    for(const row of data.slots){
        const valid=current(row);
        if(!valid||valid.temp===null||valid.minute===null||!Number.isSafeInteger(row.start)||row.start<=lastStart)return null;
        slots.push({...valid,start:row.start});lastStart=row.start;
    }
    const days=[];let lastDate='';
    for(const row of data.days){
        if(!row||!date(row.date)||row.date<data.today||row.date<=lastDate||
            !Number.isSafeInteger(row.weekday)||row.weekday<0||row.weekday>6||
            !id(row.weatherId)||!temperature(row.min)||!temperature(row.max)||row.min>row.max||
            typeof row.complete!=='boolean'||!Number.isSafeInteger(row.samples)||row.samples<1||row.samples>52)return null;
        const dayOffset=(Date.parse(row.date+'T00:00:00Z')-Date.parse(data.today+'T00:00:00Z'))/86400000;
        if(!Number.isInteger(dayOffset)||dayOffset<0||dayOffset>6)return null;
        days.push({date:row.date,weekday:row.weekday,weatherId:row.weatherId,
            min:row.min,max:row.max,complete:row.complete,samples:row.samples});lastDate=row.date;
    }
    return {version:1,revision:data.revision,serverUnix:data.serverUnix,today:data.today,
        overrideActive:data.overrideActive,current:now,slots,days};
}
function legacy(input){
    const data=parse(input);
    if(!Array.isArray(data))return null;
    const rows=[];
    for(const row of data.slice(0,8)){
        if(!Array.isArray(row))return null;
        const value=current({weatherId:row[0],hour:row[1],minute:row[2],temp:row[3]});
        if(!value||value.minute===null||value.temp===null)return null;
        rows.push(value);
    }
    return rows;
}
function degrees(value){return temperature(value)?String(value).replace('-','−')+'°':'—';}
function rangePosition(day,min,max){
    if(!day||!temperature(day.min)||!temperature(day.max)||day.min>day.max||!temperature(min)||!temperature(max)||max<min)return null;
    if(max===min)return {left:0,width:100};
    const clamp=n=>Math.max(0,Math.min(100,n));
    return {left:clamp((day.min-min)/(max-min)*100),
        width:clamp((day.max-min)/(max-min)*100)-clamp((day.min-min)/(max-min)*100)};
}
module.exports={parse,current,snapshot,legacy,degrees,rangePosition};
