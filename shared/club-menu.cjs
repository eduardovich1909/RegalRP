// Local wire/view contract for the one active bar catalogue. Prices are projected
// by the server (including its .NET rounding) and never invented by the CEF.
const NAMES={10:'Bahama Mamas West',11:'Vanilla Unicorn',12:'Tequi-la-la',13:'Diamond Penthouse'};
const ITEMS={10:[26,27,28],11:[20,21,22],12:[23,24,25],13:[29,30,31]};
const DRINKS={10:['Martini Asti','Sambuca','Campari'],11:['На корке лимона','На бруснике','Русский стандарт'],12:['Asahi','Midori','Yamazaki'],13:['Дживан','Арарат','Noyan Tapan']};
const uint=n=>Number.isSafeInteger(n)&&n>=0&&n<=2147483647;
const price=n=>uint(n)&&n>0;
function numbers(value,size){try{if(typeof value==='string')value=JSON.parse(value);}catch{return null;}return Array.isArray(value)&&value.length===size&&value.every(uint)?value:null;}
function buildCatalog(club,owner,stock,prices,canSetPrice,itemIds,translate=x=>x){
 if(!Number.isSafeInteger(club)||!Object.prototype.hasOwnProperty.call(NAMES,club)||typeof owner!=='boolean'||typeof canSetPrice!=='boolean')return null;
 const counts=numbers(stock,4),cost=numbers(prices,3),ids=numbers(itemIds,3);if(!counts||!cost||!cost.every(price)||!ids||ids.some((id,i)=>id!==ITEMS[club][i])||canSetPrice&&!owner)return null;
 return {club,venue:NAMES[club],owner,canSetPrice,materials:owner?counts[0]:null,products:DRINKS[club].map((name,index)=>({itemId:ids[index],name:translate(name),price:cost[index],stock:owner?counts[index+1]:null}))};
}
function normalize(value){
 if(!value||!Number.isSafeInteger(value.club)||!Object.prototype.hasOwnProperty.call(NAMES,value.club)||value.venue!==NAMES[value.club]||typeof value.owner!=='boolean'||typeof value.canSetPrice!=='boolean'||value.canSetPrice&&!value.owner||!Array.isArray(value.products)||value.products.length!==3)return null;
 if(value.owner?!uint(value.materials):value.materials!==null)return null;
 const products=[];for(const [index,row] of value.products.entries()){if(!row||row.itemId!==ITEMS[value.club][index]||typeof row.name!=='string'||!row.name.trim()||row.name.length>64||!price(row.price)||(value.owner?!uint(row.stock):row.stock!==null))return null;products.push({itemId:row.itemId,name:row.name,price:row.price,stock:row.stock});}
 return {club:value.club,venue:value.venue,owner:value.owner,canSetPrice:value.canSetPrice,materials:value.materials,products};
}
function allowed(catalog,action,index){return !!catalog&&Number.isSafeInteger(index)&&index>=0&&index<3&&Number.isSafeInteger(action)&&(action===0||catalog.owner&&(action===1||action===2)||catalog.canSetPrice&&action===3&&index===0);}
const artPath=itemId=>Number.isSafeInteger(itemId)&&itemId>=20&&itemId<=31?`inventoryItems/items/${itemId}.png`:null;
module.exports={buildCatalog,normalize,allowed,artPath};
