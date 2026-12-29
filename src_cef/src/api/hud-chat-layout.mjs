// Presentation rules for the compact gameplay chat and key hints.
// This is an exact signature for the old unsolicited third-party startup promotion,
// not a domain-wide filter: player messages about the same site are retained.
export function legacyPromo(value){
    if(typeof value!=='string')return false;
    const text=value.replace(/!\{[^}]*\}/g,'').replace(/<[^>]*>/g,'').replace(/\s+/g,' ').toLowerCase();
    return text.includes('rage'+'mp'+'.'+'pro')&&text.includes('хочешь сделать свой сервер')&&text.includes('бесплатные обновления');
}
const bounded=(value,min,max,fallback)=>typeof value==='number'&&Number.isFinite(value)?Math.min(max,Math.max(min,value)):fallback;
export const chatLayout=(config={})=>({timestamp:typeof config.Timestamp==='boolean'?config.Timestamp:true,shadow:typeof config.ChatShadow==='boolean'?config.ChatShadow:false,font:bounded(config.Fontsize,10,20,13),rows:bounded(config.Pagesize,5,20,5),width:bounded(config.Widthsize,0,100,35)});
export function activeKey(code,names){
    const key=Number.isInteger(code)&&code>0?names?.[code]:null;
    return typeof key==='string'&&key.trim()&&key!=='Нет'&&key!=='—'?key:null;
}
