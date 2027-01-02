<script>
    import {format} from "api/formatter";
    import { executeClientAsyncToGroup } from "api/rage";

    export let visible;
    import { isPlayer, isPhone } from 'store/hud'
    import { charUUID } from 'store/chars';
    import './main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './fonts/style.css';
    import './fonts/hudfonts/style.css';
    import { fly } from 'svelte/transition';


    import Chat from './elements/chat.svelte'
    import ButtonsInfo from './elements/buttonsinfo.svelte'
    import PetControl from './elements/petcontrol.svelte';
    import Check from './elements/check.svelte';
    import PlaceTime from './elements/placetime.svelte';
    import BattlepassNotification from './elements/battlepassnotification.svelte';
    import Notification from './elements/notification/index.svelte';
    import UseButton from './elements/usebutton.svelte';
    import KeyClamp from './elements/keyClamp.svelte';
    import DropItem from './elements/dropitem.svelte';
    import TaxiCount from './elements/taxicount.svelte';
    import ActiveCapt from './elements/activecapt.svelte';
    import EventAnounce from './elements/eventanounce.svelte';
    import WarInfo from './elements/warinfo.svelte'
    import WeekPrise from './elements/weekprise.svelte'
    import Level from './elements/level.svelte'
    import Winner from './elements/Winner.svelte'
    import Quest from './elements/quest.svelte'
    import Streamer from './elements/streamer.svelte'
    import PlayerInfo from './elements/playerinfo.svelte'
    import Lobby from './elements/lobby.svelte'
    import BizWar from './elements/bizwar.svelte'
    import Killist from './elements/killlist.svelte'
    import Radio from './elements/radio.svelte'
    import Speedometr from './elements/speedometr.svelte'
    import Gift from './elements/gift.svelte'
    import Restart from './elements/restart.svelte'
    import QuestComplite from './elements/questcomplite.svelte'
    import AdminInfo from './elements/admininfo.svelte'

    import Walkietalkie from './walkietalkie/index.svelte'
    import Phone from './phonenew/index.svelte';
    import PhoneNotify from './phonenew/indexNotify.svelte';


    let SelectPopup = "";
    let topStackHeight = 0;

    let screenX = 0;
    let screenY = 0;
    let aspectRatio = 0;

    let SafeSone = {
        x: 0,
        y: 0
    }
    let lastStatus = 0;
    let mapVisible = false;
    let greenZoneActor = 0;
    window.hudStore.greenZone = (value) => {
        greenZoneActor = value === true && Number.isSafeInteger($charUUID) && $charUUID > 0 ? $charUUID : 0;
    };
    $: if (greenZoneActor && greenZoneActor !== $charUUID) greenZoneActor = 0;

    // Match the native getMinimapAnchor normal height (screen height / 5.674)
    // and its expanded width ratio (4 / 2.53). Preserve existing CEF bounds
    // where they are taller, so the badge never falls inside the radar.
    const mapHeight = (status) => {
        if (status === 3 || !(screenY > 0) || !(aspectRatio > 0)) return 0;
        const normal = Math.max(screenY * 100 / 5.674, screenY * 10.6875 * aspectRatio);
        return status === 2 ? Math.max(normal * 4 / 2.53, screenY * 23.96 * aspectRatio) : normal;
    };
    const applyMapBounds = (map, width, status) => {
        const height = mapHeight(status);
        map.style.width = width + 'px';
        map.style.height = height + 'px';
        mapVisible = width > 0 && height > 0;
    };

    window.hud = {
        updateSafeZone: (screenWidht, screenHeight, safeZoneSize, ratio) => {
            aspectRatio = ratio;
            //console.log(`window.hud.updateSafeZone (${screenWidht}, ${screenHeight}, ${safeZoneSize}, ${aspectRatio})`)
            safeZoneSize = (((1.0 - safeZoneSize) * 0.5) * 100.0);

            screenX = screenWidht / 100;
            screenY = screenHeight / 100;

            SafeSone.x = screenX * safeZoneSize;
            SafeSone.y = screenY * safeZoneSize;
            
            let savezoneDiv = document.querySelectorAll('#hudevo');
            savezoneDiv.forEach(function(div) {
                div.style.paddingRight = div.style.paddingLeft = SafeSone.x + "px";
                div.style.paddingTop = div.style.paddingBottom = SafeSone.y + "px";
            });

            /*savezoneDiv = document.querySelector('body');
            savezoneDiv.style.width = screenWidht + "px";
            savezoneDiv.style.height = screenHeight + "px";

            savezoneDiv = document.querySelector('#viewcontainer');
            savezoneDiv.style.width = screenWidht + "px";
            savezoneDiv.style.height = screenHeight + "px";*/

            window.hud.updateMapSize (lastStatus)
        },
        updateMapSize: (status) => {
            lastStatus = status;
            const map = document.querySelector('.hudevo__map');
            if (!map) return;
            applyMapBounds(map, status === 3 ? 0 : screenX * (status === 2 ? 12.545 : 7.91) * aspectRatio, status);
        },
        updateMapWidth: (width) => {
            const map = document.querySelector('.hudevo__map');
            if (!map || !Number.isFinite(width) || width < 0) return;
            // Native sends 0 when hidden, resolution.x/(4*ratio) normally,
            // and resolution.x/(2.53*ratio) when expanded.
            const normalWidth = aspectRatio > 0 ? screenX * 100 / (4 * aspectRatio) : 0;
            const expandedWidth = aspectRatio > 0 ? screenX * 100 / (2.53 * aspectRatio) : 0;
            lastStatus = width === 0 ? 3 : normalWidth > 0 && Math.abs(width-expandedWidth) < Math.abs(width-normalWidth) ? 2 : 0;
            applyMapBounds(map, width, lastStatus);
        }
    }

    const WeaponsAmmoTypes = {"100":200,"101":200,"102":200,"103":200,"104":200,"105":200,"106":200,"107":200,"108":200,"110":200,"111":200,"112":200,"113":200,"114":200,"151":200,"152":200,"115":201,"116":201,"117":201,"118":201,"119":201,"120":201,"121":201,"122":201,"123":201,"124":201,"125":201,"153":201,"126":202,"127":202,"128":202,"129":202,"130":202,"131":202,"132":202,"133":202,"134":202,"135":202,"136":203,"137":203,"138":203,"139":203,"140":203,"154":200,"155":200,"156":200,"157":200,"158":200,"159":200,"160":200,"161":200,"162":200,"141":204,"142":204,"143":204,"144":204,"145":204,"146":204,"147":204,"148":204,"149":204};

    const GetAmmoIcon = (item) => {
        if (item > 0) {
            if (WeaponsAmmoTypes [item] && window.getItem (WeaponsAmmoTypes [item])) return window.getItem (WeaponsAmmoTypes [item]).Icon;
            else if (window.getItem (item)) return window.getItem (item).Icon;
        }
        return '';
    }  

    let weaponItemId = 0;
    window.hudStore.weaponItemId = (value) => weaponItemId = value;

    let clipSize = 0;
    window.hudStore.clipSize = (value) => clipSize = value;

    let ammo = 0;
    window.hudStore.ammo = (value) => ammo = value;

    let isWalkietalkie = false;
    window.hudStore.isWalkietalkie = (value) => isWalkietalkie = value;

    let isHudVisible = true;
    window.hudStore.isHudVisible = (value) => isHudVisible = value;

    let isHudNewPhone = false;
    let phoneInitialPage = "mainmenu";
    window.hudStore.isHudNewPhone = (value, page) => {
        phoneInitialPage = page === "maps" ? "maps" : "mainmenu";
        isHudNewPhone = value;
    };

    let isTaxiCounter = false;
    window.hudStore.isTaxiCounter = (value) => isTaxiCounter = value;


    import { normalizePhoneNotification } from "api/phone-integrity.mjs";
    import { onMount as onPhoneMount } from "svelte";
    import { executeClient as requestPhoneEvent } from "api/rage";
    let phoneNotification = false;
    const onPhoneNotification = (json) => {
        phoneNotification=normalizePhoneNotification(json);
    }
    import { addListernEvent } from 'api/functions';
    addListernEvent ("phone.notify", onPhoneNotification)
    onPhoneMount(()=>requestPhoneEvent("client.phone.notify.ready"));
        

    let hour = 0
    window.hudStore.setHour = (value) => hour = value;
    const isDay = (_hour) => {
        if (_hour == 0 || _hour == 1 || _hour == 2 || _hour == 3 || _hour == 4 || _hour == 5 || _hour == 21 || _hour == 22 || _hour == 23) return false;
        else return true;
    }
</script>
<Notification night={isDay(hour)} />
<div id="hudevo" class="regal-game-hud" class:hudevo__hide={!(visible && isHudVisible)} class:night={isDay(hour)}>
    <Chat {SafeSone} />
    <div class="hudevo__left">
        <div class="hudevo__chat_obman"></div>
        <div class="box-column hudevo__leftcenter_absolute">
            <PetControl />
            {#if isTaxiCounter}
                <TaxiCount />
            {/if}
        </div>
        <div class="hudevo__left_bottom">
            <div class="hudevo__map">
                {#if visible && isHudVisible && mapVisible && greenZoneActor > 0 && greenZoneActor === $charUUID}
                <div class="regal-zone-pill" role="status" aria-label="Зелёная зона">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3 20 6v6c0 4-3.2 7-8 9-4.8-2-8-5-8-9V6z"/><path d="m8.5 12 2.3 2.3 4.7-4.8"/></svg>
                    <span>Зелёная зона</span>
                </div>
                {/if}
            </div>
            <PlaceTime {SafeSone} />
        </div>
    </div>
    <div class="hudevo__center">
        <BattlepassNotification {SafeSone} />
        <Level />
        <ActiveCapt />
        <WarInfo />
        <EventAnounce />
        <Check />
        <WeekPrise />
        <Winner />
        <QuestComplite />
        <div class="hudevo__center_bottom">
            <UseButton />
            <KeyClamp />
            <DropItem />
            <!-- <Streamer /> -->
        </div>
    </div>
    <div class="hudevo__right">
        <div class="regal-hud-top-stack" bind:clientHeight={topStackHeight}>
            <div class="box-flex flex-start justify-start"><Gift {SafeSone}/><PlayerInfo {SafeSone}/></div>
            <Quest />
        </div>
        <div class="regal-key-hints" style:top={'max(36%, '+(topStackHeight+12)+'px)'}><ButtonsInfo /></div>
        <!-- <Lobby /> -->
        <AdminInfo />
        <BizWar />
        <Killist />
        <Radio />
        <Restart/>
        <Speedometr />
    </div>
</div>

{#if visible && isHudVisible}
    {#if isHudNewPhone}
        <div id="hudevo">
            <Phone {phoneNotification} initialPage={phoneInitialPage} />
        </div>
    {:else if phoneNotification}
        <div id="hudevo">
            <PhoneNotify {isHudNewPhone} {phoneNotification} />
        </div>
    {/if}
{/if}
<div id="hudevo" class:hudevo__hide={!(visible && isHudVisible) || !isWalkietalkie}>
    <Walkietalkie />
</div>
<style>
.regal-hud-top-stack {display:flex;flex-direction:column;align-items:flex-end;max-width:100%;}
.hudevo__map {position:relative;flex-shrink:0;}
.regal-zone-pill{position:absolute;bottom:calc(100% + 6px);left:0;pointer-events:none;display:inline-flex;align-items:center;align-self:flex-start;gap:6px;padding:4px 8px;width:max-content;max-width:100%;box-sizing:border-box;background:rgba(17,34,24,.75);border:1px solid rgba(115,180,139,.45);border-radius:6px;color:#b8dfc2;font:600 clamp(10px,.72vw,13px)/1.2 'Regal Inter',Inter,Arial,sans-serif;text-shadow:0 1px 2px #07140c;white-space:nowrap}
.regal-zone-pill svg{width:16px;height:16px;flex:none;color:#94cc9f}
</style>
