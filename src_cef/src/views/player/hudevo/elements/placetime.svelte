<script>
    import { TimeFormat } from 'api/moment'
    import { serverDateTime } from 'store/server'
    import { isInputToggled, isWaterMark, isPlayer, isHelp, isPhone, worldWeather, worldWeatherCode } from 'store/hud'
    import keys from 'store/keys'
    import keysName from 'json/keys.js'
    import { charFractionID, charOrganizationID, charMoney, charBankMoney } from 'store/chars'
    import '@/views/assets/fonts/regal-inter/font.sass';
    import CustomKey from './Key.svelte'
    import SurvivalNeeds from './survivalneeds.svelte'

    import weatherEXTRASUNNY from "../images/weather/extrasunny.svg";
    import weatherCLEAR from "../images/weather/clear.svg";
    import weatherCLOUDS from "../images/weather/clouds.svg";
    import weatherSMOG from "../images/weather/smog.svg";
    import weatherFOGGY from "../images/weather/foggy.svg";
    import weatherOVERCAST from "../images/weather/overcast.svg";
    import weatherRAIN from "../images/weather/rain.svg";
    import weatherTHUNDER from "../images/weather/thunder.svg";
    import weatherCLEARING from "../images/weather/clearing.svg";
    import weatherNEUTRAL from "../images/weather/neutral.svg";
    import weatherSNOW from "../images/weather/snow.svg";
    import weatherBLIZZARD from "../images/weather/blizzard.svg";
    import weatherSNOWLIGHT from "../images/weather/snowlight.svg";
    import weatherHALLOWEEN from "../images/weather/halloween.svg";
    const weatherIcons={EXTRASUNNY:weatherEXTRASUNNY,CLEAR:weatherCLEAR,CLOUDS:weatherCLOUDS,SMOG:weatherSMOG,FOGGY:weatherFOGGY,OVERCAST:weatherOVERCAST,RAIN:weatherRAIN,THUNDER:weatherTHUNDER,CLEARING:weatherCLEARING,NEUTRAL:weatherNEUTRAL,SNOW:weatherSNOW,BLIZZARD:weatherBLIZZARD,SNOWLIGHT:weatherSNOWLIGHT,XMAS:weatherSNOW,HALLOWEEN:weatherHALLOWEEN};
    import walletIcon from "../images/regal-wallet.svg";
    import cardIcon from "../images/regal-card.svg";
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
    {#if $worldWeather && $worldWeatherCode && weatherIcons[$worldWeatherCode]}<div class="world-weather" data-weather={$worldWeatherCode}><img src={weatherIcons[$worldWeatherCode]} alt="" />{$worldWeather}</div>{/if}
    {#if $isPlayer}
        <div class="world-time"><strong>{TimeFormat($serverDateTime,"H:mm")}</strong><span>{TimeFormat($serverDateTime,"DD.MM.YYYY")}</span></div>
    {/if}
    {#if $isPlayer}
        <div class="wallet-row" data-hud-wallet="cash" title="Наличные"><img src={walletIcon} alt="" /><strong>$ {amount($charMoney)}</strong></div>
        <div class="wallet-row" data-hud-wallet="bank" title="На карте"><img src={cardIcon} alt="" /><strong>$ {amount($charBankMoney)}</strong></div>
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
    </div>
    {#if greenZone}
        <div class="regal-zone-pill" role="status" aria-label="Зелёная зона">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3 20 6v6c0 4-3.2 7-8 9-4.8-2-8-5-8-9V6z"/><path d="m8.5 12 2.3 2.3 4.7-4.8"/></svg>
            <span>Зелёная зона</span>
        </div>
    {/if}
</div>
<style>
.hudevo__placetime {font-family:'Regal Inter',Inter,Arial,sans-serif;color:#f5f7fa;text-shadow:0 1px 2px #030405;gap:4px;margin-left:0!important;min-width:0;max-width:245px;}
.world-weather {display:flex;align-items:center;gap:6px;font-size:clamp(11px,.75vw,14px);font-weight:500;line-height:1.25;color:#d1d4d9;}
.world-weather img {width:18px;height:18px;display:block;}
.world-time {display:flex;align-items:baseline;gap:8px;white-space:nowrap;line-height:1.15;}
.world-time strong {font-size:clamp(18px,1.3vw,24px);font-weight:700;}
.world-time span,.world-location span {font-size:clamp(10px,.68vw,13px);color:#d1d4d9;}
.world-location {display:flex;flex-direction:column;gap:2px;max-width:100%;line-height:1.18;}
.world-location strong {font-size:clamp(12px,.82vw,16px);font-weight:600;overflow-wrap:anywhere;}
.wallet-row {display:flex;align-items:center;gap:8px;font-size:clamp(14px,1vw,19px);font-variant-numeric:tabular-nums;line-height:1.22;white-space:nowrap;}
.wallet-row img {width:clamp(13px,.9vw,18px);height:clamp(13px,.9vw,18px);display:block;}
.wallet-row strong {font-weight:600;}
.placetime__buttons {margin-top:5px;}
.regal-zone-pill{display:inline-flex;align-items:center;align-self:flex-start;gap:6px;padding:4px 8px;max-width:100%;box-sizing:border-box;background:rgba(17,34,24,.75);border:1px solid rgba(115,180,139,.45);border-radius:6px;color:#b8dfc2;font:600 clamp(10px,.72vw,13px)/1.2 'Regal Inter',Inter,Arial,sans-serif;text-shadow:0 1px 2px #07140c;white-space:nowrap}
.regal-zone-pill svg{width:16px;height:16px;flex:none;color:#94cc9f}
</style>
