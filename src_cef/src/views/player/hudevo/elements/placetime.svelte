<script>
    import { TimeFormat } from 'api/moment'
    import { serverDateTime } from 'store/server'
    import { isInputToggled, isWaterMark, isPlayer, isHelp, isPhone, worldWeather } from 'store/hud'
    import keys from 'store/keys'
    import keysName from 'json/keys.js'
    import { charFractionID, charOrganizationID, charMoney, charBankMoney } from 'store/chars'
    import '@/views/assets/fonts/regal-inter/font.sass';
    import CustomKey from './Key.svelte'
    import SurvivalNeeds from './survivalneeds.svelte'

    export let SafeSone;

    let isWorld = true;
    window.hudStore.isWorld = (value) => isWorld = value;

    let direction = "NE";
    window.hudStore.direction = (value) => direction = value;

    let greenZone = false;
    window.hudStore.greenZone = (value) => greenZone = value;

    let street = "";
    window.hudStore.street = (value) => street = value;

    let area = "";
    window.hudStore.area = (value) => area = value;

    let micIcon = "hud__icon-micoff";

    let microphone = 0;
    window.hudStore.microphone = (value) => {
        microphone = value;
        UpdateMicrophoneIcon ();
    }

    let isMute = false;
    window.hudStore.isMute = (value) => {
        isMute = value;
        UpdateMicrophoneIcon ();
    }

    const UpdateMicrophoneIcon = () => {
        if (isMute) micIcon = "hud__icon-micmute";
        else if (microphone) micIcon = "hud__icon-micon";
        else micIcon = "hud__icon-micoff";
    }

    
    let polygon = 0;
    window.hudStore.polygon = (value) => polygon = value;

    let radio = 0;
    window.hudStore.radio = (value) => radio = value;

    
    const amount=value=>typeof value==='number'&&Number.isFinite(value)?new Intl.NumberFormat('ru-RU',{maximumFractionDigits:0}).format(value):'—';
</script>

<div class="hudevo__placetime">
    {#if $isPlayer}<SurvivalNeeds />{/if}
    {#if $worldWeather}<div class="world-weather">{$worldWeather}</div>{/if}
    {#if $isPlayer}
        <div class="world-time"><strong>{TimeFormat($serverDateTime,"H:mm")}</strong><span>{TimeFormat($serverDateTime,"DD.MM.YYYY")}</span></div>
    {/if}
    {#if isWorld && (street || area)}
        <div class="world-location"><strong>{street}</strong><span>{area}{#if area && direction} · {direction}{/if}</span></div>
    {/if}
    {#if $isPlayer}
        <div class="wallet-row" data-hud-wallet="cash" title="Наличные"><span class="hudevoicon-wallet" aria-hidden="true"></span><strong>$ {amount($charMoney)}</strong></div>
        <div class="wallet-row" data-hud-wallet="bank" title="На карте"><span class="hudevoicon-bank" aria-hidden="true"></span><strong>$ {amount($charBankMoney)}</strong></div>
    {/if}
    <div class="placetime__buttons">
        {#if $charFractionID > 0 || $charOrganizationID > 0}
            <div class="playerinfo__box">
                <CustomKey bottom={true} keyCode={$keys[50]} nonactive={isMute || $isInputToggled}>
                    <span class="hudevoicon-radio placetime__icon" class:active={radio} class:polygon={polygon} class:mute={isMute}></span>
                    <div class="playerinfo__box_key">{keysName[$keys[50]]}</div>
                </CustomKey>
            </div>
        {/if}
        {#if $isHelp}
            <div class="playerinfo__box">
                <CustomKey bottom={true} keyCode={$keys[30]} nonactive={isMute || $isInputToggled}>
                    <span class="hud__icon-phone placetime__icon" class:active={$isPhone}></span>
                    <div class="playerinfo__box_key">{keysName[$keys[30]]}</div>
                </CustomKey>
            </div>
            <div class="playerinfo__box">
                <CustomKey bottom={true} keyCode={$keys[12]} nonactive={isMute || $isInputToggled}>
                    <span class="hud__icon-inventory placetime__icon"></span>
                    <div class="playerinfo__box_key">{keysName[$keys[12]]}</div>
                </CustomKey>
            </div>
            <div class="playerinfo__box">
                <CustomKey bottom={true} keyCode={$keys[21]} nonactive={isMute || $isInputToggled} keyDonate={true}>
                    <span class="hud__icon-money placetime__icon"></span>
                    <div class="playerinfo__box_key">{keysName[$keys[21]]}</div>
                </CustomKey>
            </div>
        {/if}
    </div>
    {#if greenZone}
        <div class="hudevo__greenzone" style="margin-bottom: -{SafeSone.y}px">
            <div class="hudevoicon-shield"></div>
            <div class="hudevo__greenzone_text"><b>Зеленая</b> зона</div>
        </div>
    {/if}
</div>
<style>
.hudevo__placetime {font-family:'Regal Inter',Inter,Arial,sans-serif;color:#f5f7fa;text-shadow:0 1px 2px #030405;gap:4px;margin-left:0!important;min-width:0;max-width:245px;}
.world-weather {font-size:clamp(11px,.75vw,14px);font-weight:500;line-height:1.25;color:#d1d4d9;}
.world-time {display:flex;align-items:baseline;gap:8px;white-space:nowrap;line-height:1.15;}
.world-time strong {font-size:clamp(18px,1.3vw,24px);font-weight:700;}
.world-time span,.world-location span {font-size:clamp(10px,.68vw,13px);color:#d1d4d9;}
.world-location {display:flex;flex-direction:column;gap:2px;max-width:100%;line-height:1.18;}
.world-location strong {font-size:clamp(12px,.82vw,16px);font-weight:600;overflow-wrap:anywhere;}
.wallet-row {display:flex;align-items:center;gap:8px;font-size:clamp(14px,1vw,19px);font-variant-numeric:tabular-nums;line-height:1.22;white-space:nowrap;}
.wallet-row span {font-size:clamp(13px,.9vw,18px);color:#d1d4d9;}
.wallet-row strong {font-weight:600;}
.placetime__buttons {margin-top:5px;}
</style>
