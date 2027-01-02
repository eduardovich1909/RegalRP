import {currencyRewardText} from '../../../../../api/regal-currency.mjs';
import {vehicleIdentity} from '../../../../../api/vehicle-identity.mjs';
// Only known semantic reward kinds and real, packaged inventory paths.
// No external image URLs or guesses based on price, rarity or title fragments.
const semantics = Object.freeze({
    'EXP':'exp','Игровая валюта':'cash','RedBucks':'rb',
    'VIP Bronze':'vip','VIP Silver':'vip','VIP Gold':'vip','VIP Platinum':'vip','VIP Diamond':'vip',
    'Лицензия на вертолёт':'license-heli','Лицензия на самолёт':'license-plane',
    'Лицензия парамедика':'license-medic','Сим-карта':'sim'
});
const folders=Object.freeze({'-1':'masks','-2':'ears','-3':'gloves','-4':'legs','-5':'bags','-6':'shoes','-7':'accessories','-8':'undershit','-11':'tops','-12':'hats','-13':'glasses','-14':'watches','-15':'bracelets'});
// Legacy catalog rows with Debug=0 are resolved only against a unique exact
// inventory name from the existing repository. No fuzzy/model-name guesses.
export function exactCatalogueItem(catalogue,name){
    if(typeof name!=='string'||!name||!catalogue||typeof catalogue!=='object')return null;
    const ids=Object.entries(catalogue).filter(([id,item])=>/^-?\d+$/.test(id)&&Number(id)!==0&&item?.Name===name)
        .map(([id])=>Number(id)).filter(Number.isSafeInteger);
    return ids.length===1?ids[0]:null;
}
export function caseRewardVisual(value,assets=globalThis.window?.regalAssets,base=globalThis.document?.cloud??'cloud/',lookup=globalThis.window?.getItem,lookupName=()=>null){
    const raw=typeof value?.title==='string'?value.title:'Неизвестный предмет';
    const sep=raw.indexOf(' | ');
    const rawName=sep<0?raw:raw.slice(0,sep);
    const title=rawName.trim()||'Неизвестный предмет';
    const description=sep<0?'':raw.slice(sep+3).trim();
    // The server's existing case row includes an exact reward name and
    // configured item identity. Non-item names take precedence over an unrelated
    // ID, just as reward-kind selection does on the server. Debug-ID rows use
    // the existing inventory catalogue solely for visual fallback.
    const kind=Object.prototype.hasOwnProperty.call(semantics,rawName)?semantics[rawName]:'item';
    const has=path=>Boolean(path&&assets&&typeof assets.has==='function'&&assets.has(path));
    const configured=Number.isSafeInteger(value?.itemId)&&value.itemId!==0?value.itemId:null;
    const id=kind==='item'?(rawName==='Маска'?-1:configured??lookupName(rawName)):null;
    const data=configured?value?.data:'';
    const paths=[];
    if(kind==='item'&&Number.isSafeInteger(id)&&id!==0){
        if(id===220&&typeof data==='string'&&/^[a-z0-9_]{1,64}$/i.test(data)) {
            const model=data.toLowerCase();
            paths.push(`inventoryItems/vehicle/${model}.png`,`img/roulette/${model}.png`);
            if(value?.image===data)paths.push(`img/roulette/${data}.png`);
        }
        const folder=folders[id];
        if(folder&&typeof data==='string'){
            const [drawable,texture,gender]=data.split('_');
            if(/^\d+$/.test(drawable??'')&&/^\d+$/.test(texture??'')&&/^(true|false)$/i.test(gender??''))
                paths.push(`inventoryItems/clothes/${gender.toLowerCase()==='true'?'male':'female'}/${folder}/${Number(drawable)}_${Number(texture)}.png`);
        }
        paths.push(`inventoryItems/items/${id}.png`);
    }
    // A row-specific legacy picture is eligible only for actual item kinds,
    // and only when the exact safe name exists in the packaged manifest.
    if(kind==='item'&&id!==220&&typeof value?.image==='string'&&/^[a-z0-9_-]{1,80}$/i.test(value.image))
        paths.push(`img/roulette/${value.image}.png`);
    const path=paths.find(has);
    const actualIcon=kind==='item'&&!path&&Number.isSafeInteger(id)&&id!==0&&typeof lookup==='function'?lookup(id)?.Icon:null;
    const icon=typeof actualIcon==='string'&&/^inv-item-[a-z0-9_-]{1,80}$/i.test(actualIcon)?actualIcon:null;
    // A real transport coupon is not a vehicle photograph. Stamp its exact
    // configured model when only the authentic coupon prop is packaged.
    const identity=id===220?vehicleIdentity(data):null;
    const couponModel=id===220&&path==='inventoryItems/items/220.png'&&typeof data==='string'&&/^[a-z0-9_]{1,64}$/i.test(data)?data:null;
    return {kind,src:path?base+path:null,icon,couponModel,vehicleName:identity?.name??null,isRL:identity?.isRL??false,title:identity?.name??title,description,fallback:kind==='item'&&!path&&!icon};
}

// Themed presentation is local to case rewards. Vehicle photos with exact model
// identity always win; absent exact models are illustrated as actual coupons.
const semanticThemes=Object.freeze({
    'Игровая валюта':'cash','RedBucks':'rb','EXP':'exp',
    'VIP Gold':'vip-gold','VIP Platinum':'vip-platinum',
    'Лицензия на вертолёт':'license-heli','Лицензия на самолёт':'license-plane',
    'Лицензия парамедика':'license-medic','Сим-карта':'sim'
});
const itemThemes=Object.freeze({
    'Кальян':[249,'hookah'],'Нож':[180,'knife'],'Бита':[183,'bat'],
    'Клюшка':[185,'golf'],'FlareGun':[110,'flare']
});
export function thematicRewardKey(art,value,lookupName=()=>null){
    if(!art||!value)return null;
    if(art.couponModel&&value.itemId===220)return 'coupon';
    if(art.kind==='item'&&Object.prototype.hasOwnProperty.call(itemThemes,art.title)){
        const [id,key]=itemThemes[art.title];
        const actual=Number.isSafeInteger(value.itemId)&&value.itemId!==0?value.itemId:lookupName(art.title);
        return actual===id?key:null;
    }
    if(art.kind!=='item'&&Object.prototype.hasOwnProperty.call(semanticThemes,art.title))return semanticThemes[art.title];
    return null;
}

export function caseRewardDisplayText(value){const a=caseRewardVisual(value,null,'');return a.kind==='rb'?currencyRewardText(a.title+(a.description?' | '+a.description:'')):a.isRL?a.title+' · RL'+(a.description?' | '+a.description:''):value?.title;}
