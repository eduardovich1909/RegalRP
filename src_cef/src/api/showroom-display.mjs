import { getVehicleArt } from './vehicle-art.mjs';
const number = v => (typeof v === 'number' || typeof v === 'string' && v.trim() !== '') && Number.isFinite(Number(v)) && Number(v)>=0 ? Number(v):null;
const price = v => Number.isSafeInteger(v)&&v>0?v:null;
export function showroomRows(raw,assets) {
    if(!Array.isArray(raw))return [];
    const seen=new Set();
    return raw.filter(r=>r&&Number.isSafeInteger(r.index)&&r.index>=0&&typeof r.modelName==='string'&&!seen.has(r.index)&&seen.add(r.index))
        .map(r=>({...r,art:getVehicleArt(r.modelName,assets),price:price(r.price),gosPrice:price(r.gosPrice),
            speed:number(r.speed),boost:number(r.boost),seat:number(r.seat),invslots:number(r.invslots),
            personalPrice:price(r.personalPrice),familyPrice:price(r.familyPrice)}));
}
export function orderShowroomRows(rows,key){
    if(!['price','speed','seat','boost'].includes(key))return [...rows];
    return [...rows].sort((a,b)=>(b[key]??-1)-(a[key]??-1)||a.index-b.index);
}
