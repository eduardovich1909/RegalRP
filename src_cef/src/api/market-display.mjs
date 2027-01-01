// Display-only projection of the native business menu. Id is the quoted
// product index, never a sorted/filtered row index or an ItemId.
const decode=name=>name.replace(/&(?:amp|lt|gt|quot|#39|#039|apos);/g,m=>({'&amp;':'&','&lt;':'<','&gt;':'>','&quot;':'"','&#39;':"'",'&#039;':"'",'&apos;':"'"})[m]||m);
const tools=new Set([2,182,184,191,194,228,234,235,236]);
export function marketRows(input,itemsInfo={}){
    if(!Array.isArray(input))return [];
    const counts=new Map();
    for(const row of input)if(row&&Number.isSafeInteger(row.Id))counts.set(row.Id,(counts.get(row.Id)||0)+1);
    // Duplicate quote indices are ambiguous. Do not present any of them.
    const rows=[];
    for(const row of input){
        if(!row||!Number.isSafeInteger(row.Id)||row.Id<0||counts.get(row.Id)!==1||!Number.isInteger(row.ItemId)||typeof row.Price!=='string'||!/^\d+\$$/.test(row.Price)||typeof row.Name!=='string')continue;
        const price=Number(row.Price.slice(0,-1)),name=decode(row.Name).trim();
        if(!Number.isSafeInteger(price)||price<=0||!name||name.length>160)continue;
        const info=itemsInfo[row.ItemId]||{};
        const special=row.ItemId===0&&['Сим-карта','Лотерейный билет'].includes(name);
        if(row.ItemId===0&&!special)continue;
        const artId=row.ItemId!==0?row.ItemId:name==='Сим-карта'?271:null;
        const category=[5,6,7].includes(info.functionType)?'food':tools.has(row.ItemId)||['Инструмент','Инструменты'].includes(info.Type)?'tools':'accessories';
        rows.push({id:row.Id,itemId:row.ItemId,name,price,artId,category,singleUse:special,description:typeof info.Description==='string'?decode(info.Description):''});
    }
    return rows;
}
export function filterMarketRows(rows,category,query){
    const value=typeof query==='string'?query.trim().toLocaleLowerCase('ru'):'';
    return rows.filter(row=>(category==='all'||category===row.category)&&(!value||row.name.toLocaleLowerCase('ru').includes(value)));
}
