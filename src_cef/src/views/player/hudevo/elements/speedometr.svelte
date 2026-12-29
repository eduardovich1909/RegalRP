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
    const icon=(base,value,large=true)=>[base,large?'hudevo__speedometr_icon':'',value===true?'active':'',value===null?'regal-vehicle-unknown':''].filter(Boolean).join(' ');
    const keyLabel=value=>value&&keysName[value]?keysName[value]:'—';
    const fuelText=state=>fuelLabel(state.fuel);
    const tripText=state=>state.tripKm===null?'—':state.tripKm.toFixed(2)+' км';
    const lightActive=state=>state.highBeam===true||state.lowBeam===true?true:state.highBeam===false&&state.lowBeam===false?false:null;
</script>

{#if $inVehicle && isToggledVehicleHud && (!snapshotMode||state.active)}
    <div id="regal-vehicle-hud" class="hudevo__speedometr" in:fly={{x:50,duration:500}} out:fly={{x:50,duration:250}}>
        <div class="hudevo__speedometr_bottom regal-vehicle-fuel">
            <div class="box-flex" title={state.fuel.applicable===false?'Без топливного бака':'Топливо: литры / ёмкость'}>
                <span class="hudevoicon-fuel" aria-hidden="true"></span>
                <span>{fuelText(state)}</span>
            </div>
        </div>
        <div class="box-column">
            <div class="box-between">
                <div class={"hudevo__speedometr_title regal-vehicle-speed "+(state.engine===false?"regal-engine-off":"")}>{state.speed===null?'—':Math.round(state.speed)}</div>
                <div class="box-column">
                    <div class="box-flex">
                        <span class={icon('hudevoicon-left',state.leftIL,false)} data-hud-state="left-indicator" data-active={hudBoolState(state.leftIL)} title={'Левый поворотник: '+flagText(state.leftIL,'включён','выключен')}></span>
                        <span class={icon('hudevoicon-right',state.rightIL,false)} data-hud-state="right-indicator" data-active={hudBoolState(state.rightIL)} title={'Правый поворотник: '+flagText(state.rightIL,'включён','выключен')}></span>
                    </div>
                    <div class="hudevo__speedometr_gray">км/ч</div>
                </div>
                <div class="box-column">
                    <span class={icon('hudevoicon-engine',state.engine)} data-hud-state="engine" data-active={hudBoolState(state.engine)} title={'Двигатель: '+flagText(state.engine,'включён','выключен')}></span>
                    <div class="hudevo__speedometr_text">{keyLabel($keys[38])}</div>
                </div>
                <div class="box-column">
                    <span class={icon('hud__icon-cruisecontrol',state.cruise)} data-hud-state="cruise" data-active={hudBoolState(state.cruise)} title={'Круиз-контроль: '+flagText(state.cruise,'включён','выключен')}></span>
                    <div class="hudevo__speedometr_text">{keyLabel($keys[28])}</div>
                </div>
                <div class="box-column">
                    <span class={icon('hudevoicon-key',state.locked)} data-hud-state="locked" data-active={hudBoolState(state.locked)} title={'Замки: '+flagText(state.locked,'закрыты','открыты')}></span>
                    <div class="hudevo__speedometr_text">{keyLabel($keys[39])}</div>
                </div>
                <div class="box-column">
                    <span class={icon('hudevoicon-bel',state.belt)} data-hud-state="belt" data-active={hudBoolState(state.belt)} title={state.beltSupported===false?'Ремень недоступен':'Ремень: '+flagText(state.belt,'пристёгнут','отстёгнут')}></span>
                    <div class="hudevo__speedometr_text">{state.beltSupported===false?'—':keyLabel($keys[53])}</div>
                </div>
            </div>
            <div class="hudevo__speedometr_fuel" title={state.fuel.percent===null?'Уровень топлива недоступен':fuelText(state)}>
                {#if state.fuel.percent!==null}<div class="filled" style:width={state.fuel.percent+'%'}></div>{/if}
            </div>
            <div class="regal-vehicle-details">
                <div><small>Передача</small><strong>{state.gear===null?'—':state.gear}</strong></div>
                <div><small>Поездка</small><strong>{tripText(state)}</strong></div>
                <div><small>Свет</small><strong><span class={icon('hudevoicon-light',lightActive(state))} data-hud-state="lights" data-active={hudBoolState(lightActive(state))}></span> {beamLabel(state)}</strong></div>
            </div>
            {#if state.doorState==='open'||state.doorState==='broken'}
                <div class="regal-vehicle-door-warning">Дверь {state.doorState==='open'?'открыта':'повреждена'}</div>
            {/if}
        </div>
    </div>
{/if}

<style>
    #regal-vehicle-hud {font-family:'Regal Inter',Inter,Arial,sans-serif;color:#F7F7F8;text-shadow:0 1px 3px rgba(0,0,0,.8);}
    #regal-vehicle-hud :global(.active) {color:#D6293E;}
    #regal-vehicle-hud :global(.filled) {background:#D6293E;}
    .regal-vehicle-speed {font-variant-numeric:tabular-nums;}
    #regal-vehicle-hud :global(.regal-engine-off) {color:#9B9EA7;}
    #regal-vehicle-hud :global(.regal-vehicle-unknown) {opacity:.45;}
    .regal-vehicle-fuel {font-size:clamp(11px,.8vw,15px)!important;white-space:nowrap;line-height:1.2!important;}
    .regal-vehicle-details {display:flex;justify-content:space-between;align-items:flex-start;gap:12px;width:100%;margin-top:5px;font-size:clamp(10px,.65vw,12px);}
    .regal-vehicle-details > div {display:flex;flex-direction:column;gap:2px;min-width:0;}
    .regal-vehicle-details small {color:#A7A9B0;font-size:inherit;}
    .regal-vehicle-details strong {font-weight:600;white-space:nowrap;}
    .regal-vehicle-details :global(.hudevo__speedometr_icon) {font-size:inherit!important;line-height:1;}
    .regal-vehicle-door-warning {margin-top:3px;color:#EAA6B0;font-size:clamp(10px,.65vw,12px);align-self:flex-end;}
</style>
