import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import {test} from 'node:test';
const text="Семья O'Connor — `название` \\ путь\nновая строка \"цитата\"";
const info={id:17,name:text,slogan:text};
const member={uuid:12,name:text};
const online={online:1,offline:0,all:1};
const noop=()=>{};
function bridge(kind){
    const events={}, calls=[], focus=[], global={menuOpened:true,menuOpen:value=>focus.push(value),tableInFocus:false,binderFunctions:{}};
    const context=vm.createContext({window:{listernEvent:(...args)=>calls.push(args)}});
    const table={getOnline:JSON.parse,getInfo:JSON.parse,getStats:JSON.parse,getMember:JSON.parse,getMembers:JSON.parse,getAccess:JSON.parse,getDepartments:JSON.parse,getDepartmentRanks:JSON.parse,getVehicles:JSON.parse,getTasks:JSON.parse,getMissions:JSON.parse,getRankName:()=>text,setRanksName:noop,setDefaultAccess:noop,setDepartmentsTag:noop};
    vm.runInNewContext(fs.readFileSync(`src_client/table/${kind}.js`,'utf8'),{gm:{events:{add:(name,fn)=>events[name]=fn}},rpc:{register:noop},mp:{gui:{emmit:source=>vm.runInContext(source,context)},events:{callRemote:noop}},global,table});
    return {fire:(name,...args)=>events[`client.${kind}.main.${name}`](...args),calls,focus,global};
}
for(const kind of ['org','frac']){
    test(`${kind}: profile strings arrive unchanged and JSON remains parseable`,()=>{
        const b=bridge(kind); b.fire('mainInit','{}',JSON.stringify(online),'{}',JSON.stringify(info),'{}','{}','[]','{}');
        assert.deepEqual(b.calls.map(x=>x[0]),['table.online','table.tableInfo','table.mainInit']);
        assert.deepEqual(JSON.parse(b.calls[1][1]),info);
    });
    test(`${kind}: member names and departments survive punctuation`,()=>{
        const b=bridge(kind); b.fire('members',JSON.stringify(member),JSON.stringify([member]));
        b.fire('updateMember',JSON.stringify(member));
        b.fire('departmentsInit',JSON.stringify([{name:text}]));
        b.fire('rankAccessInit',JSON.stringify([{name:text}]),'[]');
        assert.deepEqual(JSON.parse(b.calls[0][1]),member);
        assert.deepEqual(JSON.parse(b.calls[0][2]),[member]);
        assert.deepEqual(JSON.parse(b.calls[1][1]),member);
        assert.deepEqual(JSON.parse(b.calls[2][1]),[{name:text}]);
        assert.deepEqual(JSON.parse(b.calls[3][1]),[{name:text}]);
    });
    test(`${kind}: exact paid upgrade display payload and boolean vehicle arguments`,()=>{
        const b=bridge(kind), data=JSON.stringify([{name:text}]);
        b.fire('setUpgrate',data); b.fire('vehicles',true,data,false);
        assert.equal(b.calls[0][1],data); assert.equal(b.calls[1][1],true); assert.deepEqual(JSON.parse(b.calls[1][2]),[{name:text}]);
        if(kind==='org')assert.equal(b.calls[1][3],false);
    });
    test(`${kind}: text focus transitions restore controls without reopening a closed menu`,()=>{
        const b=bridge(kind); b.fire('inputFocus',true); assert.equal(b.global.tableInFocus,true);
        b.fire('inputFocus',false); assert.equal(b.global.tableInFocus,false);assert.deepEqual(b.focus,[false,true]);
        b.fire('inputFocus','true');assert.deepEqual(b.focus,[false,true]);
        b.global.menuOpened=false;b.fire('inputFocus',false);assert.deepEqual(b.focus,[false,true]);
    });
}
