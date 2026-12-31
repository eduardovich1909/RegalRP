import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';

const npc = fs.readFileSync(new URL('../src_client/player/npc_dialogs.js', import.meta.url), 'utf8');
const help = fs.readFileSync(new URL('../src_client/player/helpmenu.js', import.meta.url), 'utf8');

function fixture() {
    const handlers = new Map(), timers = [], calls = [], views = [];
    const mentor = {handle: 1, position: {x: 10, y: 20}};
    const other = {handle: 2, position: {x: 30, y: 40}};
    const global = {
        loggedin: true, chatActive: false, menuOpened: false, binderFunctions: {},
        menuCheck: () => global.menuOpened,
        menuOpen: () => { global.menuOpened = true; },
        menuClose: () => { global.menuOpened = false; },
        createCamera: (...args) => calls.push(['camera', ...args]),
        cameraManager: {deleteCamera: (...args) => calls.push(['delete', ...args])},
        localplayer: {freezePosition: value => calls.push(['freeze', value])},
    };
    const s = {
        global, questNameToPeds: {npc_zdobich: [mentor]},
        gm: {events: {add: (name, fn) => handlers.set(name, fn)}, discord: () => {}},
        mp: {events: {call: (name, ...args) => {
            calls.push([name, ...args]); handlers.get(name)?.(...args);
        }}, gui: {emmit: v => views.push(v), chat: {push: v => calls.push(['chat', v])}, cursor: {visible: false}}},
        translateText: v => v, setTimeout: (fn, delay) => {timers.push({fn, delay}); return timers.length;}
    };
    // RAGE exposes properties of global as unqualified global names.
    Object.defineProperty(s, "closeHelpMenu", {get: () => global.closeHelpMenu});
    // Separate strict module scopes reflect webpack: help's private flag is not an NPC variable.
    vm.runInNewContext(`(function(){'use strict';\n${help}\n})();`, s);
    const start = npc.indexOf('const startActorName =');
    const end = npc.indexOf('const rememberQuestPed =', start);
    const select = vm.runInNewContext(`(function(){'use strict';\n${npc.slice(start,end)}\nreturn selectStartQuests;})();`, s);
    return {global, handlers, timers, calls, views, mentor, other, select};
}

test('repeated mentor stream/snapshot runs exactly one intro and then opens help and awards once', () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.other);
    assert.equal(f.timers.length, 0);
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

test('one mentor visit can finish without a cross-module ReferenceError', () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.mentor);
    assert.doesNotThrow(() => f.timers[0].fn());
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
});

test('completion does not toggle a help screen already open', () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.mentor);
    f.global.binderFunctions.o_help();
    f.timers[0].fn();
    assert.equal(f.global.menuOpened,true);
    assert.equal(f.views.filter(v => v.includes('PlayerHelp')).length,1);
    f.global.closeHelpMenu();
    assert.equal(f.calls.filter(v => v[0] === 'client.battlepass.open').length,1);
});

test('completion leaves an unrelated open menu untouched and does not open awards', () => {
    const f = fixture();
    f.handlers.get('client:OnOpenHelpMenu')();
    f.select(f.mentor);
    f.global.menuOpened = true;
    f.timers[0].fn();
    assert.equal(f.global.menuOpened,true);
    assert.equal(f.views.length,0);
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
