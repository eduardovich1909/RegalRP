// Standalone CEF DevTools probe. Paste in the browser console of an isolated
// test client after the HUD mounts. Nothing is installed in normal gameplay.
(() => {
    const w=window;
    if (w.regalHudProfile && typeof w.regalHudProfile.stop==='function') w.regalHudProfile.stop();
    const state=w.vehicleState;
    if (!state || typeof state.telemetry!=='function') {
        console.log('REGAL PERF: vehicleState.telemetry is not mounted');
        return;
    }
    const original=state.telemetry, clock=()=>w.performance.now(), started=clock();
    const limit=4096, maxRunMs=600000;
    const round=n=>Math.round(n*1000)/1000;
    const heap=()=>Number.isFinite(w.performance.memory?.usedJSHeapSize)?w.performance.memory.usedJSHeapSize:null;
    const heapStart=heap();
    const series=()=>({values:new Float64Array(limit),total:0,max:0});
    const add=(s,v)=>{
        if (!Number.isFinite(v)||v<0)return;
        s.values[s.total%limit]=v;s.total++;s.max=Math.max(s.max,v);
    };
    const summarize=s=>{
        const retained=Math.min(s.total,limit);
        const sorted=Array.from(s.values.subarray(0,retained)).sort((a,b)=>a-b);
        const p=q=>retained?round(sorted[Math.ceil(retained*q)-1]):null;
        return {total:s.total,retained,p50:p(.5),p95:p(.95),p99:p(.99),max:retained?round(s.max):null};
    };
    const callback=series(),interval=series(),nextFrame=series();
    let received=0,last=null,pending=null,running=true,stopped=null;
    const report=()=>{
        const elapsedMs=Math.max(0,(running?clock():stopped)-started);
        return {running,stillAttached:w.vehicleState===state&&state.telemetry===wrapped,received,
            elapsedMs:round(elapsedMs),rateHz:elapsedMs?round(received*1000/elapsedMs):null,
            callbackMs:summarize(callback),intervalMs:summarize(interval),nextFrameMs:summarize(nextFrame),
            heapBytesStart:heapStart,heapBytesCurrent:heap()};
    };
    const stop=()=>{
        if(running){
            running=false;stopped=clock();
            if(state.telemetry===wrapped)state.telemetry=original;
            if(pending!==null){w.cancelAnimationFrame(pending);pending=null;}
        }
        return report();
    };
    function wrapped(...args){
        if(!running)return original.apply(this,args);
        const start=clock();
        if(start-started>=maxRunMs){stop();return original.apply(this,args);}
        if(last!==null)add(interval,start-last);
        last=start;received++;
        // Forward every snapshot exactly once, including exceptions.
        try{return original.apply(this,args);}
        finally{
            add(callback,clock()-start);
            // At most one outstanding RAF. This is time to the next frame
            // callback (including scheduling), NOT GPU paint/layout duration.
            if(running&&pending===null){
                // If this client lacks a working RAF diagnostic, do not mask
                // the original callback's return value or exception.
                try {
                    pending=w.requestAnimationFrame(()=>{
                        pending=null;
                        if(running)add(nextFrame,clock()-start);
                    });
                } catch { pending=null; }
            }
        }
    }
    state.telemetry=wrapped;
    w.regalHudProfile={report,stop};
    console.log('REGAL PERF: HUD measurement started. regalHudProfile.report() / .stop()');
})();
