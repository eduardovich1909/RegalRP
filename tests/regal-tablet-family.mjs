import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {test} from 'node:test';
function setup(){
 const handlers={},remote=[],views=[],opened=[];
 const global={regalUiActor:123,organizationId:17,loggedin:true,menuOpened:false,binderFunctions:{CharacterMenuOpen:v=>opened.push(v)},menuCheck(){return this.menuOpened},menuOpen(){this.menuOpened=true},menuClose(){this.menuOpened=false}};
 const published=[];
 const context=vm.createContext({window:{listernEvent:(...a)=>published.push(a),regalTablet:{setOpen:()=>{}}}});
 vm.runInNewContext(readFileSync('src_client/player/tablet.js','utf8'),{global,gm:{events:{add:(n,f)=>handlers[n]=f}},rpc:{register:()=>{}},mp:{events:{call:()=>{},callRemote:(...a)=>remote.push(a)},gui:{emmit:s=>{views.push(s);vm.runInContext(s,context);}},game:{controls:{}}}});
 global.binderFunctions.openTablet();
 return {global,remote,published,opened,fire:(n,...a)=>{assert.equal(typeof handlers[n],'function',n);handlers[n](...a);}};
}
const payload=JSON.stringify({name:"O'Connor",id:17,members:[{id:123,name:'Artem Hayes',rank:'Лидер',online:true}],balance:500,warehouse:true,garage:5,role:'Лидер'});
test('current tablet session only; stale response and membership change rejected',()=>{
 const t=setup(), s=t.global.tabletSession;
 t.fire('client.tablet.family.load',s,1);assert.deepEqual(t.remote.at(-1),['server.tablet.family.load',s,1]);
 t.fire('client.tablet.family.load',s,2);t.fire('client.tablet.family.result',s,1,123,17,payload);assert.equal(t.published.length,0);
 t.fire('client.tablet.family.result',s,2,456,17,payload);assert.equal(t.published.length,0);
 t.fire('client.tablet.family.result',s,2,123,17,payload);assert.deepEqual(t.published.at(-1),['regal.tablet.family',s,2,123,17,payload]);
 t.global.organizationId=18;t.fire('client.tablet.family.manage',s,17);assert.equal(t.opened.length,0);
 t.global.organizationId=17;t.fire('client.tablet.family.manage',s,17);assert.deepEqual(t.opened,['Organization']);assert.equal(t.global.isTabletOpen,false);
});
test('no membership never enables existing management; stale reopened session ignored',()=>{
 const t=setup(), s=t.global.tabletSession;t.global.organizationId=0;
 t.fire('client.tablet.family.load',s,1);t.fire('client.tablet.family.result',s,1,123,0,'null');assert.equal(t.published.length,1);
 t.fire('client.tablet.family.manage',s,0);assert.equal(t.opened.length,0);
 t.global.closeTablet();t.global.binderFunctions.openTablet();t.fire('client.tablet.family.result',s,1,123,0,'null');assert.equal(t.published.length,1);
});
