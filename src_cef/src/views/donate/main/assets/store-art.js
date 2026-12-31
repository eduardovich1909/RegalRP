import packages from './images/menu/packages.png';
import premium from './images/menu/premium.png';
import {getPng} from '@/views/player/menu/elements/inventory/getPng';
// Actual packaged category art is an honest fallback when legacy art was not
// included in REGAL. Use the server's item ID for actual case/reward artwork.
function local(path){return window.regalAssets?.has(path)?document.cloud+path:null;}
export function packArt(id){return local(`donate/personal/${Number(id)+1}.png`)||packages;}
export function premiumArt(name){return local(`donate/premium/${name}.svg`)||premium;}
export function caseArt(name,itemId){return (Number.isSafeInteger(itemId)&&itemId>0?local(`inventoryItems/items/${itemId}.png`):null)||local('inventoryItems/items/250.png');}
export function rewardArt(name,itemId,data){
    const item=Number.isSafeInteger(itemId)&&itemId>0?window.getItem?.(itemId):null;
    if(item&&local(`inventoryItems/items/${itemId}.png`))return getPng({ItemId:itemId,Data:typeof data==='string'?data:''},item)||null;
    return local(`img/roulette/${name}.png`);
}
