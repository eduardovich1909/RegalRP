import {offerPrice} from '../../../../api/regal-store-offer.mjs';
export function dedupeCases(rows) {
    const result=[],seen=new Set();
    for(const row of Array.isArray(rows)?rows:[]){
        if(!row||!Number.isSafeInteger(row.index)||row.index<0||row.index>2147483647||seen.has(row.index))continue;
        seen.add(row.index);result.push(row);
    }
    return result;
}
export function caseLabel(row,unique){
    if(row?.price===0&&Number.isSafeInteger(row.index)&&row.index>=0)return 'Бесплатно';
    const price=offerPrice(row?.price,'cases',row?.index,unique);
    return price===null?'Недоступно':`Купить за ${price.toLocaleString('ru-RU')} RC`;
}
export function casePriceLabel(row,unique){return caseLabel(row,unique).replace(/^Купить за /,'');}
export const validSimInput=text=>typeof text==='string'&&/^[1-9][0-9]{0,8}$/.test(text);
export const validPlateInput=text=>typeof text==='string'&&/^[A-Za-z1-9][A-Za-z0-9]{0,7}$/.test(text);
