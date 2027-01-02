import test from 'node:test';import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';import {createRequire} from 'node:module';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');const require=createRequire(new URL('../src_client/player/clubmenu.js',import.meta.url));
function runtime(){const events=new Map(),calls=[],cef=[],keys=new Set();let now=1000;class TestDate extends Date{static now(){return now;}}
 const global={loggedin:true,menuOpened:false,menuCheck(){return this.menuOpened;},menuOpen(){this.menuOpened=true;mp.gui.cursor.visible=true;calls.push(['open']);},menuClose(){this.menuOpened=false;mp.gui.cursor.visible=false;calls.push(['close']);}};
 // menuOpen/menuClose are normally called as properties of global.
 const mp={gui:{cursor:{visible:false},emmit:s=>cef.push(s)},events:{callRemote:(...args)=>calls.push(args)},game:{controls:{isDisabledControlJustReleased:(_,key)=>keys.delete(key),isControlJustReleased:()=>false}}};
 const ctx=vm.createContext({global,mp,gm:{events:{add:(n,f)=>events.set(n,f)},discord:()=>{}},require,translateText:x=>x,Date:TestDate});vm.runInContext(read('src_client/player/clubmenu.js'),ctx);return{events,calls,cef,global,keys,step:()=>events.get('render')(),advance:()=>now+=500,open:(owner=false,canSetPrice=false)=>events.get('openAlco')(12,1,owner,[10,2,3,0],[75,115,150],canSetPrice,[23,24,25]),action:(session,action,index)=>events.get('client.club.action')(session,action,index)};}
test('real native club bridge opens scoped CEF and only submits authoritative displayed quote and current club',()=>{
 const r=runtime();r.open();assert.equal(r.global.openAlco,true);assert.match(r.cef[0],/window\.regalClubMenu\.setOpen\(true, 1,/);assert.match(r.cef[0],/Tequi-la-la/);assert.match(r.cef[0],/Asahi/);assert.match(r.cef[0],/"itemId":23/);
 r.action(0,0,0);r.action(1,0,3);r.action(1,1,0);r.action(1,2,0);r.action(1,3,0);assert.equal(r.calls.filter(x=>x[0]==='menu_alco').length,0);
 r.action(1,0,1);assert.deepEqual(r.calls.at(-1),['menu_alco',0,1,12,115]);r.action(1,0,1);assert.equal(r.calls.filter(x=>x[0]==='menu_alco').length,1);
 r.advance();r.action(1,0,2);assert.deepEqual(r.calls.at(-1),['menu_alco',0,2,12,150]);
 r.events.get('client.club.close')(1);assert.equal(r.global.openAlco,false);r.action(1,0,0);assert.equal(r.calls.filter(x=>x[0]==='menu_alco').length,2);
});
test('manager actions and final price permission are separate; stale update, close and stale session are ignored',()=>{
 const r=runtime();r.open(true,false);r.action(1,1,2);assert.deepEqual(r.calls.at(-1),['menu_alco',1,2,12,150]);r.advance();r.action(1,2,0);assert.deepEqual(r.calls.at(-1),['menu_alco',2,0,12,75]);r.advance();r.action(1,3,0);assert.equal(r.calls.filter(x=>x[0]==='menu_alco').length,2);
 r.events.get('client.club.update')(10,1,true,[1,2,3,4],[80,120,160],true,[26,27,28]);assert.equal(r.cef.length,1);
 r.events.get('client.club.update')(12,1,true,[1,2,3,4],[80,120,160],false,[23,24,25]);assert.match(r.cef.at(-1),/setCatalog\(1,/);r.action(1,0,0);assert.deepEqual(r.calls.at(-1),['menu_alco',0,0,12,80]);
 r.events.get('client.club.close')(1);r.open(true,true);r.advance();r.action(1,0,0);assert.equal(r.global.openAlco,true);r.action(2,3,0);assert.equal(r.global.openAlco,false);assert.deepEqual(r.calls.at(-1),['menu_alco',3,0,12,75]);
});
test('native fallback keyboard, invalid catalog and game state lifecycle do not leak menus',()=>{
 const r=runtime();r.events.get('openAlco')(12,1,false,[1,2,3,4],[75,115],false,[23,24,25]);assert.equal(r.global.openAlco,false);r.open();r.keys.add(173);r.step();assert.match(r.cef.at(-1),/clubMenuKey.*ArrowDown/);r.keys.add(200);r.step();assert.equal(r.global.openAlco,false);
 r.open();r.global.isDeath=true;r.step();assert.equal(r.global.openAlco,false);assert.equal(r.global.menuOpened,false);
});
test('server remote checks actual venue, exact quote and live privilege before any stock/wallet operation',()=>{
 const source=read('dotnet/resources/NeptuneEvo/Fractions/Fabrication.cs');const remote=source.slice(source.indexOf('public static void RemoteEvent_alcoMenu'),source.indexOf('public static void SetAlcoholPrice'));
 for(const guard of ['IsLiveClubActor(player)','ValidRequest(action,index,club,fractionId)','CanPerform(action,manager,manager&&player.IsFractionLeader(fractionId))','QuoteMatches(DrinksPrices[index],clubStock.PriceModifier,expectedPrice)'])assert.ok(remote.indexOf(guard)>=0&&remote.indexOf(guard)<remote.indexOf('switch (action)'),guard);
 for(const existing of ['alcoCounts[index] <= 0','Chars.Repository.isFreeSlots','UpdateData.CanIChange','Treasury.TryAcquire','MoneySystem.Wallet.Change','treasury.Adjust','Chars.Repository.AddNewItem','BattlePass.Repository.UpdateReward','ClubsStocks[fractionId].UpdateLabel()','"openInput"'])assert.ok(remote.includes(existing),existing);
 assert.ok(remote.indexOf('lock(Chars.Repository.InventoryDragGate)')<remote.indexOf('lock(Manager.MembershipGate)')&&remote.indexOf('lock(Manager.MembershipGate)')<remote.indexOf('CanPerform(action'));
 assert.ok(source.includes('member.UUID==character.UUID&&ReferenceEquals(Manager.GetFractionMemberData(character.UUID),member)'));
 const setter=source.slice(source.indexOf('public static void SetAlcoholPrice'));assert.ok(setter.includes('CustomColShape.GetDataToEnum(player,ColShapeEnums.BuyPoints)!=fracId')&&setter.includes('player.IsFractionLeader(fracId)')&&setter.includes('price < 50 || price > 150'));
 assert.ok(!read('src_client/player/clubmenu.js').includes('new global.NativeMenu'));assert.ok(read('src_client/admin/spectate.js').includes('new global.NativeMenu'));
});

test('all twelve real item IDs match their server venue and packaged PNG art; foreign art IDs fail closed',()=>{
 const {buildCatalog,normalize,artPath}=require('../../shared/club-menu.cjs');
 for(const [club,ids] of [[10,[26,27,28]],[11,[20,21,22]],[12,[23,24,25]],[13,[29,30,31]]]){
  const catalog=buildCatalog(club,false,[0,1,2,3],[75,115,150],false,ids);assert.ok(catalog);assert.deepEqual(catalog.products.map(x=>x.itemId),ids);assert.ok(normalize(catalog));
  for(const id of ids){const b=fs.readFileSync(new URL('../client_packages/interface/cloud/'+artPath(id),import.meta.url));assert.equal(b.subarray(1,4).toString(),'PNG');assert.equal(b.readUInt32BE(16),512);assert.equal(b.readUInt32BE(20),512);}
  assert.equal(buildCatalog(club,false,[0,1,2,3],[75,115,150],false,[ids[1],ids[0],ids[2]]),null);
  catalog.products[0].itemId=100;assert.equal(normalize(catalog),null);
 }assert.equal(artPath(100),null);
});
test('all 12 visible alcohol types follow actual CEF and server item descriptions, no unsupported specificity',async()=>{
 const {typeFor}=await import('../src_cef/src/api/club-menu.mjs');const cef=read('src_cef/src/json/itemsInfo.js'),server=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs');
 const list=[[20,'RusDrink1','Алкогольный напиток','Алкогольный напиток'],[21,'RusDrink2','Алкогольный напиток','Алкогольный напиток'],[22,'RusDrink3','Водка','водка'],[23,'YakDrink1','Пиво','Пиво'],[24,'YakDrink2','Ликёр','ликер'],[25,'YakDrink3','Виски','виски'],[26,'LcnDrink1','Игристое вино','Игристое вино'],[27,'LcnDrink2','Ликёр','ликер'],[28,'LcnDrink3','Горький ликёр','Горький ликер'],[29,'ArmDrink1','Коньяк','коньяк'],[30,'ArmDrink2','Коньяк','коньяк'],[31,'ArmDrink3','Винный напиток','винный напиток']];
 for(const [id,key,type,description] of list){assert.equal(typeFor(id),type);assert.ok(cef.split('\n').some(l=>l.includes(`[ItemId.${key}]`)&&l.includes(description)&&l.includes('Спиртное')),key);assert.ok(server.split('\n').some(l=>l.includes(`ItemId.${key}, new ItemsInfo`)&&l.includes(description)&&l.includes('Спиртное')),key);}
 assert.equal(typeFor(999),'Алкогольный напиток');
});
