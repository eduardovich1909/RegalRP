import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';

const npc = fs.readFileSync(new URL('../src_client/player/npc_dialogs.js', import.meta.url), 'utf8');
const auth = fs.readFileSync(new URL('../src_client/player/auth.js', import.meta.url), 'utf8');
const help = fs.readFileSync(new URL('../src_client/player/helpmenu.js', import.meta.url), 'utf8');

function fixture() {
    const handlers = new Map(), timers = [], calls = [], views = [];
    const mentor = {type:'ped', handle: 1, position: {x: 10, y: 20}, getVariable: () => 'npc_zdobich'};
    const other = {type:'ped', handle: 2, position: {x: 30, y: 40}, getVariable: () => 'npc_other'};
    const peds = [mentor, other];
    const global = {
        loggedin: false, chatActive: false, menuOpened: false, binderFunctions: {},
        menuCheck: () => global.menuOpened,
        menuOpen: () => { global.menuOpened = true; },
        menuClose: () => { global.menuOpened = false; },
        createCamera: (...args) => calls.push(['camera', ...args]),
        cameraManager: {deleteCamera: (...args) => calls.push(['delete', ...args])},
        localplayer: {freezePosition: value => calls.push(['freeze', value]), setVisible:()=>{}, remoteId:9},
        refreshLocalInvincibility:()=>{}, SetWalkStyle:()=>{}, SetFacialClipset:()=>{}, setPlayerToGround:()=>{},
        wait:async()=>{}, FadeScreen:()=>{},
    };
    const s = {
        global, questNameToPeds: {npc_zdobich: [mentor]},
        gm: {events: {add: (name, fn) => handlers.set(name, fn)}, discord: () => {}},
        authScene:{stop:()=>{}},
        mp: {peds:{forEach: fn=>peds.forEach(fn), exists:ped=>peds.includes(ped)}, events: {callRemote:(...args)=>calls.push(['remote',...args]), call: (name, ...args) => {
            calls.push([name, ...args]); handlers.get(name)?.(...args);
        }}, gui: {emmit: v => views.push(v), chat: {push: v => calls.push(['chat', v])}, cursor: {visible: false}}},
        translateText: v => v, setTimeout: (fn, delay) => {timers.push({fn, delay}); return timers.length;}
    };
    // RAGE exposes properties of global as unqualified global names.
    Object.defineProperty(s, "closeHelpMenu", {get: () => global.closeHelpMenu});
    // Separate strict module scopes reflect webpack: help's private flag is not an NPC variable.
    vm.runInNewContext(`(function(){'use strict';\n${help}\n})();`, s);
    const start = npc.indexOf('const startActorName =');
    const end = npc.indexOf('gm.events.add("pedStreamIn"', start);
    const select = vm.runInNewContext(`(function(){'use strict';\n${npc.slice(start,end)}\nreturn selectStartQuests;})();`, s);
    vm.runInNewContext(auth.slice(auth.indexOf("gm.events.add('ready',"),auth.indexOf('gm.events.add("initAwards"')), s);
    return {global, handlers, timers, calls, views, mentor, other, peds, select, ready:()=>handlers.get('ready')()};
}

test('repeated mentor stream/snapshot runs exactly one intro and then opens help and awards once', async () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.other);
    assert.equal(f.timers.length, 0);
    await f.ready();
    f.select(f.mentor);
    f.select(f.mentor);
    f.select(f.mentor);
    assert.equal(f.timers.length, 1, 'one camera/freeze timer for repeated mentor discovery');
    assert.equal(f.global.isNewChar, true, 'ready compensation still sees a new character');
    assert.equal(f.timers[0].delay, 5000);
    f.timers[0].fn();
    assert.equal(f.global.isNewChar, false);
    assert.deepEqual(f.calls.filter(v => v[0] === 'freeze'), [['freeze',true],['freeze',false]]);
    assert.equal(f.calls.filter(v => v[0] === 'camera').length,1);
    assert.equal(f.calls.filter(v => v[0] === 'delete').length,1);
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
    f.select(f.mentor);
    f.global.closeHelpMenu(); f.global.closeHelpMenu();
    assert.equal(f.calls.filter(v => v[0] === 'client.battlepass.open').length,1);
    assert.equal(f.timers.length,1);
});

test('one mentor visit can finish without a cross-module ReferenceError', async () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    await f.ready();
    f.select(f.mentor);
    assert.doesNotThrow(() => f.timers[0].fn());
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
});

test('completion does not toggle a help screen already open', async () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    await f.ready();
    f.select(f.mentor);
    f.global.binderFunctions.o_help();
    f.timers[0].fn();
    assert.equal(f.global.menuOpened,true);
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
    f.global.closeHelpMenu();
    assert.equal(f.calls.filter(v => v[0] === 'client.battlepass.open').length,1);
});

test('completion leaves an unrelated open menu untouched and does not open awards', async () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    await f.ready();
    f.select(f.mentor);
    f.global.menuOpened = true;
    f.timers[0].fn();
    assert.equal(f.global.menuOpened,true);
    assert.equal(f.views.filter(v => v.includes("PlayerHelp")).length,0);
    f.global.closeHelpMenu();
    assert.equal(f.calls.filter(v => v[0] === 'client.battlepass.open').length,0);
});

test('ordinary help open/close is still an independent toggle without awards', () => {
    const f = fixture();
    f.global.binderFunctions.o_help();
    assert.equal(f.global.menuOpened,true);
    f.global.binderFunctions.o_help();
    assert.equal(f.global.menuOpened,false);
    assert.equal(f.calls.filter(v => v[0] === 'client.battlepass.open').length,0);
});

test('new character intro waits for native ready and discovers mentor already streamed before flag', async () => {
    const f = fixture();
    f.select(f.mentor); // initial quest snapshot/stream can precede server creation notice
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.mentor);
    assert.equal(f.timers.length, 0, 'must not take camera before ready is finished');
    await f.ready();
    assert.equal(f.timers.length, 1, 'ready rescans already streamed mentor without another snapshot');
    assert.equal(f.calls.filter(v => v[0] === 'remote' && v[1] === 'IsCompensation').length,0);
    f.timers[0].fn();
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
});

test('missing or non-streamed mentor is not used; late native discovery starts once', async () => {
    const f = fixture();
    f.mentor.handle = 0;
    f.handlers.get('client:OnOpenHelpMenu')();
    await f.ready();
    assert.equal(f.timers.length,0);
    f.select(f.mentor);
    assert.equal(f.timers.length,0);
    f.mentor.handle = 1;
    f.select(f.mentor); f.select(f.mentor);
    assert.equal(f.timers.length,1);
});

test('ordinary ready still requests compensation and never opens starter camera', async () => {
    const f = fixture();
    await f.ready();
    f.select(f.mentor);
    assert.equal(f.timers.length,0);
    assert.equal(f.calls.filter(v => v[0] === 'remote' && v[1] === 'IsCompensation').length,1);
});

test('ready does not require another mentor stream or quest snapshot after creation notice', async () => {
    const f = fixture();
    f.select(f.mentor);
    f.handlers.get('client:OnOpenHelpMenu')();
    await f.ready();
    assert.equal(f.timers.length,1);
});
