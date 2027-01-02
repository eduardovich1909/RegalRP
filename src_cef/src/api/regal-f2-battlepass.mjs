const integer=n=>Number.isSafeInteger(n)&&n>=0;
// Canonical ItemId enum uses -15..-1 for clothes and armor. Other
// reward types do not use signed item IDs, and all reward IDs stay unsigned.
const itemId=(id,type)=>integer(id)||(type===0&&Number.isSafeInteger(id)&&id>=-15&&id<0);
const flag=x=>typeof x==='boolean';
const text=x=>typeof x==='string';
const error=()=>({state:'error',scope:null,data:null,columns:[]});
function track(rows){
    if(!Array.isArray(rows)||rows.length>1000)throw Error('invalid reward track');
    const result=new Map();
    for(const row of rows){
        if(!row||!integer(row.Id)||row.Id>1000||![-1,0,1,2,3].includes(row.Type)||!integer(row.Count)||
            !itemId(row.ItemId,row.Type)||!text(row.Name)||!text(row.Data)||!flag(row.Claimed)||result.has(row.Id))throw Error('invalid reward');
        result.set(row.Id,row);
    }
    return result;
}
function validTasks(rows){
    return Array.isArray(rows)&&rows.length<=1000&&rows.every(row=>row&&integer(row.Id)&&text(row.Text)&&text(row.Name)&&
        integer(row.Count)&&integer(row.MaxCount)&&integer(row.Exp)&&integer(row.Money)&&flag(row.Done)&&flag(row.Claimed)&&flag(row.Available)&&flag(row.Selected));
}
export function parseSnapshot(raw,actor){
    try{
        if(!raw||!['loading','error','closed','ready'].includes(raw.state))return error();
        if(raw.state==='loading')return {state:'loading',scope:null,data:null,columns:[]};
        if(raw.state==='error')return error();
        if(!integer(actor)||actor===0||raw.scope!==actor)return error();
        if(raw.state==='closed')return {state:'closed',scope:actor,data:null,columns:[]};
        const d=raw.data;
        if(!d||d.Actor!==actor||!integer(d.Season)||d.Season===0||!integer(d.Level)||!integer(d.Exp)||
            !integer(d.MaxExp)||d.MaxExp===0||!integer(d.MaxLevel)||d.MaxLevel===0||!integer(d.Time)||
            !integer(d.BonusMinutes)||d.BonusMinutes===0||!integer(d.BonusExp)||!flag(d.IsPremium)||
            !validTasks(d.Day)||!validTasks(d.Week)||!validTasks(d.Missions))return error();
        const free=track(d.Free),premium=track(d.Premium);
        const columns=[...new Set([...free.keys(),...premium.keys()])].sort((a,b)=>a-b).map(id=>({id,free:free.get(id)||null,premium:premium.get(id)||null}));
        return {state:'ready',scope:actor,data:d,columns};
    }catch{return error();}
}
