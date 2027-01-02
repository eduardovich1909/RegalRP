import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const source = fs.readFileSync(new URL('../src_client/utils/cef.js', import.meta.url), 'utf8');
const handlers = new Map(), browsers = [], errors = [];
const context = {
    gm: { events: { add: (name, cb) => handlers.set(name, cb) } },
    mp: {
        gui: { cursor: {}, chat: {show(){}} },
        game: {ui: {setPauseMenuActive(){}}},
        events: {callRemote(...args){errors.push(args)}},
        browsers: {new(url) {
            const browser = { url, commands: [], destroyed: false, execute(s){this.commands.push(s)}, markAsChat(){}, destroy(){this.destroyed=true} };
            browsers.push(browser); return browser;
        }}
    },
    global: {FadeScreen(){ throw new Error('bridge must not own game fades') }},
    setTimeout(){ throw new Error('startup must not use a timer') }
};
vm.runInNewContext(source, context);
const send = (name, ...args) => handlers.get(name)(...args);
const emit = s => context.mp.gui.emmit(s);
emit('boot');
send('client.init', 1);
emit('first');
send('client:AuthInit');
assert.deepEqual(browsers[0].commands, ['window.regalAuthBridgeOffer?.(1)']);
send('client:AuthBridgeReady', 0);
assert.deepEqual(browsers[0].commands, ['window.regalAuthBridgeOffer?.(1)']);
send('client:AuthBridgeReady', 1);
assert.deepEqual(browsers[0].commands, ['window.regalAuthBridgeOffer?.(1)', 'boot','first','window.regalAuthBridgeFlushed?.()']);
send('client:AuthInit');
send('client:AuthBridgeReady', 1);
emit('live');
assert.equal(browsers[0].commands.at(-1),'live');
assert.equal(browsers[0].commands.length,5,'duplicate or reauth must not fade or reflush');
send('client.init', 1);
assert.equal(browsers[0].destroyed,true);
emit('new session');
send('client:AuthBridgeReady', 1);
assert.deepEqual(browsers[1].commands, []);
send('client:AuthInit');
send('client:AuthBridgeReady', 2);
assert.deepEqual(browsers[1].commands, ['window.regalAuthBridgeOffer?.(2)','new session','window.regalAuthBridgeFlushed?.()']);
send('client.init', 1);
emit('stale queued data');
send('client:AuthInit');
send('client.init', 1);
emit('only current data');
send('client:AuthBridgeReady', 3);
assert.deepEqual(browsers[3].commands, []);
send('client:AuthInit');
send('client:AuthBridgeReady', 4);
assert.deepEqual(browsers[3].commands, ['window.regalAuthBridgeOffer?.(4)','only current data','window.regalAuthBridgeFlushed?.()']);
assert.deepEqual(errors,[]);
console.log('PASS native bridge: FIFO startup, current generation only, duplicate/remount idempotence, browser replacement');
