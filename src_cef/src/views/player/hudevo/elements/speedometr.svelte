<script>
    import { fly } from 'svelte/transition';
    import { inVehicle } from 'store/hud';
    import { storeSettings } from 'store/settings';
    import keys from 'store/keys';
    import keysName from 'json/keys.js';
    import { emptyVehicleHud, normalizeVehicleHud, hudBoolState, fuelLabel, beamLabel } from 'api/vehicle-hud-state.mjs';
    import '@/views/assets/fonts/regal-inter/font.sass';


    let state=$state(emptyVehicleHud());
    let snapshotMode=$state(false);
    let visibleSetting=$state(null);
    let isToggledVehicleHud=$derived(visibleSetting??($storeSettings.HudSpeed!==false));

    const legacyNumber=value=>typeof value==="number"&&Number.isFinite(value)&&value>=0?value:null;
    const legacyBool=value=>typeof value==="boolean"?value:null;
    const legacy=(field,value)=>{if(!snapshotMode)state={...state,[field]:value};};
    const legacyFuel=value=>{
        if(!snapshotMode)state={...state,fuel:{liters:legacyNumber(value),capacity:null,percent:null,applicable:null}};
    };
    // These callbacks remain for older client paths and settings. Once the
    // authoritative snapshot arrives, individual late callbacks cannot leak
    // a previous vehicle's lock/fuel/speed into the current driver's display.
    window.vehicleState={
        telemetry(raw){
            const next=normalizeVehicleHud(raw);
            if(!next||(snapshotMode&&next.epoch<state.epoch))return;
            snapshotMode=true;state=next;
        },
        speed:value=>legacy('speed',legacyNumber(value)),
        maxSpeed:value=>legacy('maxSpeed',legacyNumber(value)),
        fuel:legacyFuel,
        autoPilot:()=>{},
        belt:value=>legacy('belt',legacyBool(value)),
        cruiseControl:value=>legacy('cruise',legacyBool(value)),
        rightIL:value=>legacy('rightIL',legacyBool(value)),
        leftIL:value=>legacy('leftIL',legacyBool(value)),
        doors:value=>legacy('locked',legacyBool(value)),
        engine:value=>legacy('engine',legacyBool(value)),
        isToggledVehicleHud:value=>{if(typeof value==="boolean")visibleSetting=value;}
    };
    const flagText=(value,on,off)=>value===true?on:value===false?off:'неизвестно';

    const keyLabel=value=>value&&keysName[value]?keysName[value]:'—';
    const fuelText=state=>fuelLabel(state.fuel);
    const tripText=state=>state.tripKm===null?'—':state.tripKm.toFixed(2)+' км';
    const lightActive=state=>state.highBeam===true||state.lowBeam===true?true:state.highBeam===false&&state.lowBeam===false?false:null;
    const fraction=(speed,max)=>speed!==null&&max!==null&&max>0?Math.max(0,Math.min(1,speed/max)):0;
    let progress=$derived(fraction(state.speed,state.maxSpeed));
    const point=(ratio,radius)=>{const a=(202+136*ratio)*Math.PI/180;return [158+radius*Math.cos(a),143+radius*Math.sin(a)];};
    let end=$derived(point(progress,126));
    const ticks=Array.from({length:33},(_,i)=>({from:point(i/32,116),to:point(i/32,i%8===0?104:110),ratio:i/32,major:i%8===0}));
</script>

{#if $inVehicle && isToggledVehicleHud && (!snapshotMode||state.active)}
    <div id="regal-vehicle-hud" class="hudevo__speedometr" class:rev-limit={state.revLimit} in:fly={{x:50,duration:350}} out:fly={{x:50,duration:200}}>
      <div class="digital-reading">
        <svg class="regal-speed-arc" viewBox="0 0 316 144" aria-hidden="true">
            <path d="M41.17 95.80 A126 126 0 0 1 274.83 95.80" fill="none" stroke="#fff" stroke-width="2" opacity=".22"/>
            {#if progress>0}<path class="arc-active" d="M41.17 95.80 A126 126 0 0 1 274.83 95.80" pathLength="100" stroke-dasharray={progress*100+' 100'} fill="none" stroke="#fff" stroke-width="4" stroke-linecap="round"/><circle class="arc-dot" cx={end[0]} cy={end[1]} r="3.3" fill="white"/>{/if}
            {#each ticks as tick}<line class:arc-tick-active={progress>0&&tick.ratio<=progress} x1={tick.from[0]} y1={tick.from[1]} x2={tick.to[0]} y2={tick.to[1]} stroke="#fff" opacity={progress>0&&tick.ratio<=progress?1:tick.major ? .4 : .25} stroke-width={tick.major?2.4:1.8} stroke-linecap="round"/>{/each}
        </svg>
        <div class="signals">
          <span data-hud-state="left-indicator" data-active={hudBoolState(state.leftIL)} title={'Левый поворотник: '+flagText(state.leftIL,'включён','выключен')}><svg viewBox="0 0 16 16" aria-hidden="true"><path d="M13 8H3l5-5M3 8l5 5" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/></svg></span>
          <span data-hud-state="right-indicator" data-active={hudBoolState(state.rightIL)} title={'Правый поворотник: '+flagText(state.rightIL,'включён','выключен')}><svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10L8 3m5 5-5 5" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/></svg></span>
        </div>
        <div class="speed-reading">
          <strong class={"hudevo__speedometr_title regal-vehicle-speed "+(state.engine===false?"regal-engine-off":"")}>{state.speed===null?'—':Math.round(state.speed)}</strong>
          <span class="units">КМ/Ч</span>
        </div>
        <div class="trip" title="Пробег поездки">{state.tripKm===null?'—':state.tripKm.toFixed(2)} <small>км</small></div>
        <strong class="gear" title="Передача">{state.gear===null?'—':state.gear}</strong>
      </div>
      <div class="digital-bottom">
        <div class="status-row">
          <span class="status-icon" data-hud-state="engine" data-active={hudBoolState(state.engine)} title={'Двигатель: '+flagText(state.engine,'включён','выключен')+' · '+keyLabel($keys[38])}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7 7h3V4h5v3h3l2 3h2v7h-3l-2 2H8l-3-3H2v-6h3zM10 4h5M8 3h9" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></svg></span>
          <span class="status-icon" data-hud-state="doors" data-active={state.doorState==='closed'?'true':state.doorState===null?'unknown':'false'} title={state.doorState==='open'?'Дверь открыта':state.doorState==='broken'?'Дверь повреждена':state.doorState==='closed'?'Двери закрыты':'Двери: неизвестно'}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 3h10l5 8v9H4v-8zM5 12h15M14 15h3" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></svg></span>
          <span class="status-icon" class:high-beam={state.highBeam===true} data-hud-state="lights" data-active={hudBoolState(lightActive(state))} title={'Свет: '+beamLabel(state)}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 5c6-1 10 2 10 7s-4 8-10 7zM17 7h5m-5 5h5m-5 5h5" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></svg></span>
          <span class="status-icon" data-hud-state="belt" data-active={hudBoolState(state.belt)} title={state.beltSupported===false?'Ремень недоступен':'Ремень: '+flagText(state.belt,'пристёгнут','отстёгнут')+' · '+keyLabel($keys[53])}><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="4.3" r="2.55" fill="none" stroke="currentColor" stroke-width="1.7"/><path d="M7.5 9.1c.7-.85 1.5-1.15 2.5-1.15h1.7c1.25 0 2.15.8 2.6 2l1.5 4.1h3.5l1.1 6.1M7.5 9.1 5.3 14.8l1 5.4M8 16h6.9l1.8 4.2" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/><path d="M17.9 6.9 5.9 20.2" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round"/><path d="m11.6 14.4 2.1 1.9" stroke="#151515" stroke-width="1.1" stroke-linecap="round"/></svg></span>
          <span class="status-icon" data-hud-state="cruise" data-active={hudBoolState(state.cruise)} title={'Круиз-контроль: '+flagText(state.cruise,'включён','выключен')+' · '+keyLabel($keys[28])}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 17a9 9 0 1 1 16 0M12 12l5-5" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/><circle cx="12" cy="12" r="2" fill="currentColor"/></svg></span>
          <span class="status-icon" data-hud-state="locked" data-active={hudBoolState(state.locked)} title={'Замки: '+flagText(state.locked,'закрыты','открыты')+' · '+keyLabel($keys[39])}><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2" fill="none" stroke="currentColor" stroke-width="1.7"/><path d="M8 10V7a4 4 0 0 1 8 0v3M12 14v3" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg></span>
        </div>
        <div class="fuel-group" title={state.fuel.applicable===false?'Без топливного бака':'Топливо: литры / ёмкость'}>
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 21V4a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v17M2 21h16M7 5h6v6H7zM16 13h2c2 0 3 1 3 3v2c0 1.8-2 2-2 0V7l-2-2" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round"/></svg>
          <div class="hudevo__speedometr_fuel" title={state.fuel.percent===null?'Уровень топлива недоступен':fuelText(state)}>{#if state.fuel.percent!==null}<div class="filled" style:width={state.fuel.percent+'%'}></div>{/if}</div>
          <span class="fuel-reading">{fuelText(state)}</span>
        </div>
      </div>
      {#if state.doorState==='open'||state.doorState==='broken'}<div class="regal-vehicle-door-warning">Дверь {state.doorState==='open'?'открыта':'повреждена'}</div>{/if}
    </div>
{/if}

<style>
    #regal-vehicle-hud {font-family:'Regal Inter',Inter,Arial,sans-serif;color:#fff;text-shadow:0 1px 2px #030405;display:flex;flex-direction:column;gap:7px;align-self:flex-end;width:clamp(235px,17vw,326px);font-variant-numeric:tabular-nums;}
    .digital-reading {position:relative;aspect-ratio:326/165;width:100%;}
    .regal-speed-arc {position:absolute;width:100%;height:auto;inset:0 auto auto 0;}
    .speed-reading {position:absolute;top:33%;left:50%;transform:translateX(-50%);display:flex;flex-direction:column;align-items:center;}
    .units {font-size:clamp(10px,.73vw,14px);font-weight:700;color:#e3e3e3;line-height:1.35;}
    #regal-vehicle-hud .regal-vehicle-speed {font-size:clamp(47px,4.27vw,82px);font-weight:700;letter-spacing:-.05em;line-height:.95;width:auto;margin:0;text-align:center;}
    #regal-vehicle-hud .regal-engine-off {color:#b3b6bc;}
    .signals {position:absolute;top:51%;left:4%;right:4%;display:flex;justify-content:space-between;align-items:center;}
    .signals span {color:#d1d4d9;opacity:.5;width:19px;height:19px;}
    .signals span[data-active='true'] {opacity:1;color:#e6b64b;}
    .gear {position:absolute;right:9%;top:67%;font-size:clamp(18px,1.51vw,29px);line-height:1;color:#fff;}
    .trip {position:absolute;left:5%;top:71%;display:flex;flex-direction:column;align-items:center;gap:3px;font-size:clamp(11px,.78vw,15px);font-weight:700;line-height:1;white-space:nowrap;}
    .trip small {font-size:clamp(9px,.57vw,11px);font-weight:400;}
    .digital-bottom {width:80%;margin:auto;display:flex;flex-direction:column;gap:8px;}
    .status-row {display:grid;grid-template-columns:repeat(6,1fr);gap:8px;align-items:center;}
    .status-icon {display:grid;place-items:center;min-height:18px;color:#85888d;opacity:.65;}
    .status-icon svg {display:block;width:clamp(15px,1.1vw,21px);height:clamp(15px,1.1vw,21px);}
    .status-icon[data-active='true'] {opacity:.8;color:#fff;}
    .status-icon[data-active='false'] {opacity:.8;color:#ed2528;}
    .status-icon.high-beam {color:#338cff;opacity:.8;}
    .fuel-group {display:flex;align-items:center;gap:8px;width:100%;}
    .fuel-group svg {width:clamp(15px,1.05vw,20px);height:clamp(15px,1.05vw,20px);color:#e6b64b;opacity:.8;flex:none;}
    .fuel-reading {white-space:nowrap;font-size:clamp(10px,.7vw,13px);font-weight:600;line-height:1;}
    #regal-vehicle-hud .hudevo__speedometr_fuel {flex:1;height:3px;margin:0;background:rgba(255,255,255,.25);border-radius:1px;overflow:hidden;}
    #regal-vehicle-hud .hudevo__speedometr_fuel :global(.filled) {background:#e6b64b;height:100%;}
    #regal-vehicle-hud.rev-limit .regal-vehicle-speed {animation:rev-limit-text .65s ease-in-out infinite alternate;}
    .rev-limit .arc-active,.rev-limit .arc-tick-active {animation:rev-limit-stroke .65s ease-in-out infinite alternate;}
    .rev-limit .arc-dot {animation:rev-limit-dot .65s ease-in-out infinite alternate;}
    @keyframes rev-limit-text {from{color:#df181f}to{color:#ff4848}}
    @keyframes rev-limit-stroke {from{stroke:#df181f}to{stroke:#ff4848}}
    @keyframes rev-limit-dot {from{fill:#df181f}to{fill:#ff4848}}
    @media(prefers-reduced-motion:reduce){#regal-vehicle-hud.rev-limit .regal-vehicle-speed{animation:none;color:#ed2528}.rev-limit .arc-active,.rev-limit .arc-tick-active{animation:none;stroke:#ed2528}.rev-limit .arc-dot{animation:none;fill:#ed2528}}
    .regal-vehicle-door-warning {color:#eaa6b0;font-size:11px;text-align:right;}
</style>
