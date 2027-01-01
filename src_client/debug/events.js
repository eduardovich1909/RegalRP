const eventAdd = mp._events.add;
const {createClientPerf} = require('./clientPerf.js');
const nativePerfClock = () => typeof performance !== 'undefined' && typeof performance.now === 'function'
    ? performance.now() : Date.now();
const clientPerf = createClientPerf(nativePerfClock);
global.regalClientPerf = clientPerf;

global.gm = {};

gm.events = {};
gm.events.add = (eventName, handler, profileLabel = null) => {
    eventAdd(eventName, function () {
        // No timer reads, sample allocations or payload inspection in the normal
        // path. Only the explicitly labelled local callbacks are measured.
        const token = profileLabel && global.loggedin === true && clientPerf.enabled
            ? clientPerf.begin(profileLabel) : null;
        try {
            const argsResult = handler.apply(null, arguments);
            if (argsResult instanceof Promise)
                argsResult.catch(e => crushLog("eventAdd.1", eventName, e.stack));
        } catch (e) {
            crushLog("eventAdd.2", eventName, e.stack);
        } finally {
            if (token !== null) clientPerf.end(profileLabel,token);
        }
    });
}


// A local developer/CEF console action; no RPC or server call, no player data.
gm.events.add('regal.clientPerf.control', action => {
    if (global.loggedin !== true || global.isAdmin !== true) return;
    if (action === 'start') clientPerf.start();
    else if (action === 'stop') clientPerf.stop();
    else if (action !== 'report') return;
    mp.console.logInfo('[REGAL PERF] '+JSON.stringify(clientPerf.report()),true);
});

/*
const eventRemove = mp._events.remove;

mp.events.remove = (eventName, args) => {
    return eventRemove(eventName, function () {
        try {
            const argsResult = args.apply(null, arguments);
            if (argsResult instanceof Promise)
                argsResult.catch(e => crushLog("eventRemove.1", eventName, e.stack));
        } catch (e) {
            crushLog("eventRemove.2", eventName, e.stack);
        }
    });
}*/