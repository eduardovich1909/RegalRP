// Actual camera uploader returns a direct HTTPS Imgur image URL; never load
// arbitrary hosts/credentials/script schemes from legacy gallery rows.
const CAPACITY=25;
const IMAGE=/^https:\/\/i\.imgur\.com\/[A-Za-z0-9]{1,64}\.(?:jpg|jpeg|png|gif|webp)$/i;
const storedLink=value=>typeof value==='string'&&value.length>0&&value.length<=2048;
const displayLink=value=>storedLink(value)&&value.trim()===value&&IMAGE.test(value)?value:null;
function timeOf(value){
    if(typeof value!=='string'||value.length>64)return null;
    // Older DateTime rows sometimes lacked an offset. They represent server
    // (Moscow) local time, not the clock/time zone of the player's device.
    if(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?$/.test(value))value+='+03:00';
    if(!/^\d{4}-\d{2}-\d{2}T/.test(value))return null;
    const n=Date.parse(value);return Number.isFinite(n)?n:null;
}
function parseRows(raw){
    try{if(typeof raw==='string')raw=JSON.parse(raw);}catch{return null;}
    if(!Array.isArray(raw))return null;
    const result=[];
    for(const row of raw){
        if(!Array.isArray(row)||!storedLink(row[0]))continue;
        result.push([row[0],typeof row[1]==='string'&&row[1].length<=64?row[1]:null]);
    }
    return result;
}
function orderedRows(raw){
    const rows=parseRows(raw);
    if(rows===null)return null;
    return rows.map((row,index)=>({row,index,time:timeOf(row[1])})).sort((a,b)=>{
        if(a.time===null&&b.time===null)return b.index-a.index;
        if(a.time===null)return 1;if(b.time===null)return -1;
        return b.time-a.time||b.index-a.index;
    }).map(x=>x.row);
}
// The native RAGE client only parses/orders rows; defer locale/time-zone
// formatters to the CEF viewer so native module init needs no ICU support.
let formats=null;
function photoDate(row){
    const value=timeOf(row?.[1]);
    if(value===null)return {day:'unknown',title:'Дата неизвестна',time:''};
    if(formats===null){
        const timeZone='Europe/Moscow';
        formats={day:new Intl.DateTimeFormat('sv-SE',{timeZone,year:'numeric',month:'2-digit',day:'2-digit'}),title:new Intl.DateTimeFormat('ru-RU',{timeZone,year:'numeric',month:'long',day:'numeric'}),time:new Intl.DateTimeFormat('ru-RU',{timeZone,hour:'2-digit',minute:'2-digit',hourCycle:'h23'})};
    }
    return {day:formats.day.format(value),title:formats.title.format(value).replace(/\s*г\.$/,''),time:formats.time.format(value)};
}
function groupRows(rows){
    const groups=new Map();
    for(const row of rows||[]){
        const info=photoDate(row);
        if(!groups.has(info.day))groups.set(info.day,{...info,rows:[]});
        groups.get(info.day).rows.push(row);
    }
    return Array.from(groups.values());
}
module.exports={CAPACITY,storedLink,displayLink,timeOf,parseRows,orderedRows,photoDate,groupRows};
