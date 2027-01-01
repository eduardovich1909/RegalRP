// Local, opt-in performance measurements. No event payload, player identity,
// or other gameplay state is retained or sent to the server.
const SAMPLE_LIMIT = 4096;
const MAX_RUN_MS = 10 * 60 * 1000;
const round = value => Math.round(value * 1000) / 1000;

class Samples {
    constructor() {
        this.values = new Float64Array(SAMPLE_LIMIT);
        this.total = 0;
        this.max = 0;
    }
    add(value) {
        if (!Number.isFinite(value) || value < 0) return;
        this.values[this.total % SAMPLE_LIMIT] = value;
        this.total++;
        if (value > this.max) this.max = value;
    }
    report() {
        const retained = Math.min(this.total, SAMPLE_LIMIT);
        const sorted = Array.from(this.values.subarray(0, retained)).sort((a,b)=>a-b);
        const percentile = q => retained ? round(sorted[Math.ceil(retained*q)-1]) : null;
        return {total:this.total,retained,p50:percentile(.5),p95:percentile(.95),p99:percentile(.99),max:this.total?round(this.max):null};
    }
}

function createClientPerf(clock) {
    let enabled = false, started = 0, stopped = 0;
    let metrics = new Map();
    const metric = label => {
        if (!metrics.has(label))
            metrics.set(label, {events:0,last:null,duration:new Samples(),interval:new Samples()});
        return metrics.get(label);
    };
    const stop = now => {
        if (enabled) {
            stopped = Math.max(started,now);
            enabled = false;
        }
    };
    const activeTime = () => {
        if (!enabled) return null;
        const now = clock();
        if (now - started >= MAX_RUN_MS) {
            stop(now);
            return null;
        }
        return now;
    };
    const occurrence = (label, now) => {
        const item = metric(label);
        if (item.last !== null) item.interval.add(now - item.last);
        item.last = now;
        item.events++;
    };
    return {
        get enabled() { return enabled; },
        start() {
            metrics = new Map();
            started = stopped = clock();
            enabled = true;
        },
        stop() { if (enabled) stop(clock()); },
        begin(label) {
            const now = activeTime();
            if (now === null) return null;
            occurrence(label,now);
            return now;
        },
        end(label, token) {
            if (!enabled || token === null || token < started) return;
            metric(label).duration.add(clock()-token);
        },
        recordSnapshot() {
            const now = activeTime();
            if (now !== null) occurrence('native.vehicle.snapshotDispatch',now);
        },
        report() {
            if (enabled) activeTime();
            const elapsedMs = Math.max(0,(enabled?clock():stopped)-started);
            const summary = {};
            for (const [label,item] of metrics)
                summary[label] = {events:item.events,rateHz:elapsedMs?round(item.events*1000/elapsedMs):null,
                    duration:item.duration.report(),interval:item.interval.report()};
            return {enabled,elapsedMs:round(elapsedMs),sampleLimit:SAMPLE_LIMIT,metrics:summary};
        }
    };
}

module.exports = { createClientPerf };
