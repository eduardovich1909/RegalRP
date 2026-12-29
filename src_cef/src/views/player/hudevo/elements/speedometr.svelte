<script>
    import { fly } from 'svelte/transition';
    import { inVehicle } from 'store/hud';
    import { storeSettings } from 'store/settings';
    import keys from 'store/keys';
    import keysName from 'json/keys.js';
    import { emptyVehicleHud, normalizeVehicleHud, hudBoolState, fuelLabel, beamLabel } from 'api/vehicle-hud-state.mjs';
    import '@/views/assets/fonts/regal-inter/font.sass';

    import engineIcon from '../images/regal-engine.svg';
    import doorIcon from '../images/regal-door.svg';
    import lightIcon from '../images/regal-light.svg';
    import beltIcon from '../images/regal-belt.svg';
    import fuelIcon from '../images/regal-fuel.svg';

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
    const icon=(base,value,large=true)=>[base,large?'hudevo__speedometr_icon':'',value===true?'active':'',value===null?'regal-vehicle-unknown':''].filter(Boolean).join(' ');
    const keyLabel=value=>value&&keysName[value]?keysName[value]:'—';
    const fuelText=state=>fuelLabel(state.fuel);
    const tripText=state=>state.tripKm===null?'—':state.tripKm.toFixed(2)+' км';
    const lightActive=state=>state.highBeam===true||state.lowBeam===true?true:state.highBeam===false&&state.lowBeam===false?false:null;
</script>

{#if $inVehicle && isToggledVehicleHud && (!snapshotMode||state.active)}
    <div id="regal-vehicle-hud" class="hudevo__speedometr" in:fly={{x:50,duration:350}} out:fly={{x:50,duration:200}}>
      <div class="digital-reading">
        <div class="driving-state">
          <div class="signals">
            <span class={icon('hudevoicon-left',state.leftIL,false)} data-hud-state="left-indicator" data-active={hudBoolState(state.leftIL)} title={'Левый поворотник: '+flagText(state.leftIL,'включён','выключен')}></span>
            <span class={icon('hudevoicon-right',state.rightIL,false)} data-hud-state="right-indicator" data-active={hudBoolState(state.rightIL)} title={'Правый поворотник: '+flagText(state.rightIL,'включён','выключен')}></span>
          </div>
          <strong class="gear" title="Передача">{state.gear===null?'—':state.gear}</strong>
          <small class="trip" title="Пробег поездки">{tripText(state)}</small>
        </div>
        <div class="speed-reading">
          <span class="units">КМ/Ч</span>
          <strong class={"hudevo__speedometr_title regal-vehicle-speed "+(state.engine===false?"regal-engine-off":"")}>{state.speed===null?'—':Math.round(state.speed)}</strong>
        </div>
      </div>
      <div class="digital-bottom">
        <div class="status-row">
          <span class="status-icon" data-hud-state="engine" data-active={hudBoolState(state.engine)} title={'Двигатель: '+flagText(state.engine,'включён','выключен')+' · '+keyLabel($keys[38])}><img src={engineIcon} alt="Двигатель" /></span>
          <span class="status-icon" data-hud-state="doors" data-active={state.doorState==='closed'?'true':state.doorState===null?'unknown':'false'} title={state.doorState==='open'?'Дверь открыта':state.doorState==='broken'?'Дверь повреждена':state.doorState==='closed'?'Двери закрыты':'Двери: неизвестно'}><img src={doorIcon} alt="Двери" /></span>
          <span class="status-icon" class:high-beam={state.highBeam===true} data-hud-state="lights" data-active={hudBoolState(lightActive(state))} title={'Свет: '+beamLabel(state)}><img src={lightIcon} alt="Свет" /></span>
          <span class="status-icon" data-hud-state="belt" data-active={hudBoolState(state.belt)} title={state.beltSupported===false?'Ремень недоступен':'Ремень: '+flagText(state.belt,'пристёгнут','отстёгнут')+' · '+keyLabel($keys[53])}><img src={beltIcon} alt="Ремень" /></span>
          <span class="status-icon hud__icon-cruisecontrol" data-hud-state="cruise" data-active={hudBoolState(state.cruise)} title={'Круиз-контроль: '+flagText(state.cruise,'включён','выключен')+' · '+keyLabel($keys[28])}></span>
          <span class="status-icon hudevoicon-key" data-hud-state="locked" data-active={hudBoolState(state.locked)} title={'Замки: '+flagText(state.locked,'закрыты','открыты')+' · '+keyLabel($keys[39])}></span>
        </div>
        <div class="fuel-group" title={state.fuel.applicable===false?'Без топливного бака':'Топливо: литры / ёмкость'}>
          <div class="fuel-reading"><img src={fuelIcon} alt="Топливо" /><span>{fuelText(state)}</span></div>
          <div class="hudevo__speedometr_fuel" title={state.fuel.percent===null?'Уровень топлива недоступен':fuelText(state)}>{#if state.fuel.percent!==null}<div class="filled" style:width={state.fuel.percent+'%'}></div>{/if}</div>
        </div>
      </div>
      {#if state.doorState==='open'||state.doorState==='broken'}<div class="regal-vehicle-door-warning">Дверь {state.doorState==='open'?'открыта':'повреждена'}</div>{/if}
    </div>
{/if}

<style>
    #regal-vehicle-hud {font-family:'Regal Inter',Inter,Arial,sans-serif;color:#f5f7fa;text-shadow:0 1px 2px #030405;display:flex;flex-direction:column;gap:7px;align-self:flex-end;width:clamp(235px,14.2vw,272px);font-variant-numeric:tabular-nums;}
    .digital-reading {display:flex;align-items:flex-end;justify-content:space-between;gap:10px;}
    .speed-reading {display:flex;flex-direction:column;align-items:flex-end;gap:0;}
    .units {font-size:clamp(10px,.65vw,12px);font-weight:600;letter-spacing:.02em;color:#d1d4d9;line-height:1;}
    #regal-vehicle-hud .regal-vehicle-speed {font-size:clamp(44px,3.3vw,64px);font-weight:800;letter-spacing:-.03em;line-height:.98;width:auto;margin:0;text-align:right;}
    #regal-vehicle-hud .regal-engine-off {color:#b3b6bc;}
    .driving-state {display:flex;flex-direction:column;gap:3px;align-items:flex-start;min-width:0;}
    .signals {display:flex;gap:8px;align-items:center;}
    .signals :global(.hudevoicon-left),.signals :global(.hudevoicon-right) {font-size:12px;margin:0;color:#d1d4d9;opacity:.38;}
    .signals :global([data-active='true']) {opacity:1;color:#e6b64b;}
    .gear {font-size:clamp(15px,1vw,20px);line-height:1;color:#f5f7fa;}
    .trip {font-size:clamp(10px,.74vw,13px);line-height:1.2;color:#d1d4d9;white-space:nowrap;}
    .digital-bottom {display:flex;justify-content:space-between;align-items:flex-start;gap:8px;}
    .status-row {display:flex;gap:4px;align-items:center;flex-wrap:nowrap;flex-shrink:0;}
    .status-icon {display:grid;place-items:center;min-width:16px;min-height:18px;font-size:16px;color:#d1d4d9;opacity:.46;line-height:1;}
    .status-icon img {display:block;}
    .status-icon[data-active='true'] {opacity:1;color:#f5f7fa;}
    .status-icon[data-active='false'] img {filter:grayscale(1);}
    .status-icon[data-active='unknown'] {opacity:.27;}
    .status-icon.high-beam {color:#559eeb;opacity:1;}
    .status-icon[data-hud-state='lights']:not(.high-beam) img {filter:grayscale(1);}
    .status-icon[data-hud-state='doors'][data-active='false'] {opacity:1;color:#d6293e;}
    .fuel-group {display:flex;flex-direction:column;gap:4px;min-width:0;flex:1;}
    .fuel-reading {display:flex;align-items:center;justify-content:flex-end;gap:5px;white-space:nowrap;font-size:clamp(10px,.7vw,13px);font-weight:600;line-height:1;}
    .fuel-reading img {display:block;}
    #regal-vehicle-hud .hudevo__speedometr_fuel {width:100%;height:2px;margin:0;background:rgba(3,4,5,.75);border-radius:1px;overflow:hidden;}
    #regal-vehicle-hud .hudevo__speedometr_fuel :global(.filled) {background:#e6b64b;height:100%;}
    .regal-vehicle-door-warning {color:#eaa6b0;font-size:11px;text-align:right;}
</style>
