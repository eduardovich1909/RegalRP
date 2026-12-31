// Match PurchaseStore.TryPrice exactly for the positive signed-int RB amounts
// used by the server, including one-use marker and decimal half-up rounding.
const max=2147483647;
const validId=n=>Number.isSafeInteger(n)&&n>=0&&n<=max;
const validPrice=n=>Number.isSafeInteger(n)&&n>0&&n<=max;
export function parseOffer(unique){
    if(typeof unique!=='string')return null;
    const parts=unique.split('_');
    if(parts.length!==3||!['packages','cases'].includes(parts[0])||!['0','1'].includes(parts[2]))return null;
    const raw=parts[1].replace(/^[\x09-\x0d\x20]+|[\x09-\x0d\x20]+$/g,'');if(!/^[+-]?\d+$/.test(raw))return null;
    const id=Number(raw);if(!validId(id))return null;
    return {category:parts[0],id,redeemed:parts[2]==='1'};
}
export function offerPrice(price,category,id,unique){
    if(!validPrice(price)||!validId(id)||!['packages','cases'].includes(category))return null;
    const offer=parseOffer(unique);
    // Integer numerator avoids binary floating-point half-cent discrepancies.
    return offer&&!offer.redeemed&&offer.category===category&&offer.id===id?Math.max(1,Math.floor((price*7+5)/10)):price;
}
export function caseTotal(unit,id,count,unique){
    if(!validPrice(unit)||!Number.isSafeInteger(count)||count<1||count>100)return null;
    return offerPrice(unit*count,'cases',id,unique);
}
export function premiumPrice(item){return item&&validId(item.id)&&item.id<=4&&validPrice(item.price)?item.price:null;}
export function resolveOffer(unique,packages,cases){
    const offer=parseOffer(unique);
    if(!offer||offer.redeemed)return null;
    const list=offer.category==='packages'?packages:cases;
    if(!Array.isArray(list))return null;
    const key=offer.category==='packages'?'id':'index';
    const matches=list.filter(row=>row&&row[key]===offer.id);
    if(matches.length!==1)return null;
    const item=matches[0],price=offerPrice(item.price,offer.category,offer.id,unique);
    if(price===null)return null;
    return {...offer,item,price};
}
