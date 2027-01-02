import assert from 'node:assert/strict';
import {caseRewardVisual,exactCatalogueItem,thematicRewardKey} from '../src_cef/src/views/donate/main/elements/roulette/case-reward-art.mjs';
const assets=new Set(['inventoryItems/items/-1.png','inventoryItems/items/-9.png','inventoryItems/items/1.png','inventoryItems/items/220.png','inventoryItems/vehicle/bmx.png','inventoryItems/clothes/male/tops/12_2.png','inventoryItems/items/-11.png']);
const catalogue={'1':{Name:'Аптечка'},'-9':{Name:'Бронежилет'},'110':{Name:'Flare Gun',Icon:'inv-item-Flare-Gun'}};
const lookup=id=>catalogue[id],byName=name=>exactCatalogueItem(catalogue,name);
const pick=(value)=>caseRewardVisual(value,assets,'cloud/',lookup,byName);
assert.deepEqual(pick({title:'VIP Bronze | 1 день',itemId:1}),{kind:'vip',src:null,icon:null,couponModel:null,vehicleName:null,isRL:false,title:'VIP Bronze',description:'1 день',fallback:false});
assert.equal(pick({title:'Маска | 1 штука',itemId:-1}).src,'cloud/inventoryItems/items/-1.png');
assert.equal(pick({title:'Маска | 1 штука',itemId:0}).src,'cloud/inventoryItems/items/-1.png');
assert.equal(pick({title:'Бронежилет',itemId:-9}).src,'cloud/inventoryItems/items/-9.png');
assert.equal(pick({title:'Аптечка',itemId:0}).src,'cloud/inventoryItems/items/1.png','exact catalogue fallback');
assert.equal(pick({title:'Bmx',itemId:220,data:'Bmx'}).src,'cloud/inventoryItems/vehicle/bmx.png');
assert.equal(pick({title:'UnknownModel',itemId:220,data:'absent'}).src,'cloud/inventoryItems/items/220.png');
assert.equal(pick({title:'Buffalo2',itemId:220,data:'Buffalo2'}).couponModel,'Buffalo2','authentic voucher stamped with exact model, not a fabricated render');
assert.equal(pick({title:'Bmx',itemId:220,data:'Bmx'}).couponModel,null,'exact packaged vehicle image wins');
assert.equal(caseRewardVisual({title:'Buffalo2',itemId:220,data:'Buffalo2',image:'Bmx'},new Set(['img/roulette/Bmx.png','inventoryItems/items/220.png']),'cloud/').src,'cloud/inventoryItems/items/220.png','never substitute another model');
assert.equal(pick({title:'Кофта',itemId:-11,data:'12_2_true'}).src,'cloud/inventoryItems/clothes/male/tops/12_2.png');
for(const [title,kind] of [['EXP','exp'],['Игровая валюта','cash'],['RedBucks','rb'],['Лицензия на вертолёт','license-heli'],['Лицензия на самолёт','license-plane'],['Лицензия парамедика','license-medic'],['Сим-карта','sim']]){
    const res=pick({title,itemId:1});
    assert.equal(res.kind,kind);assert.equal(res.src,null);assert.equal(res.fallback,false);
}
assert.equal(pick({title:'Неизвестный предмет',itemId:null}).fallback,true);
assert.equal(pick({title:'Потерянный предмет',itemId:666666}).fallback,true);
assert.equal(pick({title:'FlareGun',itemId:110}).icon,'inv-item-Flare-Gun');
assert.equal(pick({title:'Незнакомый',itemId:999,image:'../1'}).src,null);
assert.equal(exactCatalogueItem({'1':{Name:'Same'},'2':{Name:'Same'}},'Same'),null);
assert.equal(exactCatalogueItem(catalogue,'аптечка'),null);
console.log('PASS exact local inventory catalogue, signed IDs, semantic collision guards, vehicle/variant and unknown fallback');

const themed=(value,lookupName=()=>null)=>thematicRewardKey(pick(value),value,lookupName);
assert.equal(themed({title:'VIP Gold'}),'vip-gold');
assert.equal(themed({title:'VIP Platinum'}),'vip-platinum');
assert.equal(themed({title:'VIP Bronze'}),null,'uncreated tier keeps established visual');
assert.equal(themed({title:'Кальян',itemId:249}),'hookah');
assert.equal(themed({title:'Нож',itemId:180}),'knife');
assert.equal(themed({title:'Бита',itemId:null},()=>183),'bat');
assert.equal(themed({title:'Клюшка',itemId:185}),'golf');
assert.equal(themed({title:'FlareGun',itemId:110}),'flare');
assert.equal(themed({title:'FlareGun',itemId:249}),null,'mismatched ID never themed');
assert.equal(themed({title:'Bmx',itemId:220,data:'Bmx'}),null,'exact existing vehicle image wins');
assert.equal(themed({title:'Buffalo2',itemId:220,data:'Buffalo2'}),'coupon','only genuine transport coupon');
const {readFileSync,readdirSync}=await import('node:fs');
const {createHash}=await import('node:crypto');
const artRoot='src_cef/src/views/donate/main/elements/roulette/reward-art';
const pngNames=readdirSync(artRoot);
assert.equal(pngNames.length,15);
const pngHashes=new Set();let artBytes=0;
for(const name of pngNames){
 const bytes=readFileSync(artRoot+'/'+name);
 assert.equal(bytes.subarray(0,8).toString('hex'),'89504e470d0a1a0a');
 assert.equal(bytes.readUInt32BE(16),288);
 assert.equal(bytes.readUInt32BE(20),224);
 assert.equal(bytes[25],6);
 pngHashes.add(createHash('sha256').update(bytes).digest('hex'));artBytes+=bytes.length;
}
assert.equal(pngHashes.size,15);assert.ok(artBytes<2*1024*1024);
console.log('PASS 15 unique transparent theme sprites, exact semantic/id mapping and bounded case-only assets');
