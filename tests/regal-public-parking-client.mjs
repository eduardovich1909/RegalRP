import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],scripts=[],noop=()=>{};
let menuOpen=false;
vm.runInNewContext(fs.readFileSync('src_client/vehicle/publicParking.js','utf8'),{
 gm:{events:{add:(n,f)=>events[n]=f},discord:noop},mp:{gui:{emmit:s=>scripts.push(s)},events:{callRemote:(...x)=>calls.push(x)}},
 global:{menuCheck:()=>menuOpen,menuOpen:()=>menuOpen=true,menuClose:()=>menuOpen=false}
});
const menu='1234567890abcdef1234567890abcdef',next='1234567890abcdef1234567890abcdee',token='0123456789abcdef0123456789abcdef',offer2='0123456789abcdef0123456789abcdee';
const open=(m=menu,rows=[{id:1,model:'bati2',number:'BA123',status:'available',token,price:200},{id:2,model:'faggio',number:'AB123',status:'occupied',token:offer2,price:200}])=>events['client.publicParking.open'](JSON.stringify({menu:m,scope:123,site:'Demo',free:1,total:2,safe:true,rows}));
const deliver=(m,id)=>events['client.publicParking.deliver'](m,id);
open();assert(scripts.at(-1).includes('PlayerPublicParking'));assert(!scripts.at(-1).includes(token));
deliver(menu,2);deliver(menu,9);deliver(next,1);assert.deepEqual(calls,[]);
deliver(menu,1);deliver(menu,1);assert.deepEqual(calls.splice(0),[['server.publicParking.deliver',menu,1,token]]);
events['client.publicParking.close'](next);assert(menuOpen);
events['client.publicParking.close'](menu);assert(!menuOpen);
open(menu);open(next,[{id:1,model:'bati2',number:'BA123',status:'available',token:offer2,price:200}]);
deliver(menu,1);assert.deepEqual(calls,[]);deliver(next,1);assert.deepEqual(calls.splice(0),[['server.publicParking.deliver',next,1,offer2]]);
events['client.publicParking.close'](next);
open(menu,[{id:1,model:'bati2',number:'BA123',status:'available',token:'bad',price:200}]);deliver(menu,1);assert.deepEqual(calls,[]);
events['client.publicParking.exit'](menu);assert.deepEqual(calls.splice(0),[['server.publicParking.close',menu]]);
open(menu,[{id:3,model:'t20',number:'T20DEMO',status:'stored',token,price:100},{id:4,model:'adder',number:'AD123',status:'unavailable',reason:'Транспорт закреплён за гаражом',token:offer2,price:100}]);
deliver(menu,4);assert.deepEqual(calls,[]);
deliver(menu,3);assert.deepEqual(calls.splice(0),[['server.publicParking.deliver',menu,3,token]]);
deliver(menu,3);assert.deepEqual(calls,[]);events['client.publicParking.close'](menu);
// Already-live vehicles route for free even when storage delivery pads are full.
events['client.publicParking.open'](JSON.stringify({menu,scope:123,site:'Demo',free:0,total:2,safe:true,rows:[
 {id:5,model:'adder',number:'BA321',status:'road',token,price:null},
 {id:6,model:'adder',number:'AB321',status:'stored',token:offer2,price:200}
]}));
assert(scripts.at(-1).includes('"route":true'));assert(!scripts.at(-1).includes(token));
deliver(menu,6);assert.deepEqual(calls,[]);
deliver(menu,5);deliver(menu,5);assert.deepEqual(calls.splice(0),[['server.publicParking.deliver',menu,5,token]]);
events['client.publicParking.close'](menu);
console.log('PASS public parking bridge one-use exact menu, stored delivery and free live-vehicle route with full pads');
