import assert from 'node:assert/strict';
import {caseRewardVisual,exactCatalogueItem} from '../src_cef/src/views/donate/main/elements/roulette/case-reward-art.mjs';
const assets=new Set(['inventoryItems/items/-1.png','inventoryItems/items/-9.png','inventoryItems/items/1.png','inventoryItems/items/220.png','inventoryItems/vehicle/bmx.png','inventoryItems/clothes/male/tops/12_2.png','inventoryItems/items/-11.png']);
const catalogue={'1':{Name:'Аптечка'},'-9':{Name:'Бронежилет'},'110':{Name:'Flare Gun',Icon:'inv-item-Flare-Gun'}};
const lookup=id=>catalogue[id],byName=name=>exactCatalogueItem(catalogue,name);
const pick=(value)=>caseRewardVisual(value,assets,'cloud/',lookup,byName);
assert.deepEqual(pick({title:'VIP Bronze | 1 день',itemId:1}),{kind:'vip',src:null,icon:null,couponModel:null,title:'VIP Bronze',description:'1 день',fallback:false});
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
