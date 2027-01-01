<script>
    import { itemsInfo } from 'json/itemsInfo.js'
    import { serverDonatMultiplier } from 'store/server'
    import { charWanted, charUUID } from 'store/chars'
    import { isWaterMark, isPlayer } from 'store/hud'
    import { fly } from 'svelte/transition';
    import '@/views/assets/fonts/regal-inter/font.sass';
    export let SafeSone;
    
    let serverName = "";
    window.setServerName = (name) => serverName = name;

    let serverPlayerId = 0;
    window.serverStore.serverPlayerId = (value) => serverPlayerId = value;
    let serverOnline = null;
    window.serverStore.serverOnline = value => {serverOnline=Number.isSafeInteger(value)&&value>=0?value:null;};

    let weaponItemId = 0;
    window.hudStore.weaponItemId = (value) => weaponItemId = value;

    let clipSize = 0;
    window.hudStore.clipSize = (value) => clipSize = value;

    let ammo = 0;
    window.hudStore.ammo = (value) => ammo = value;

    let isShow = false;

    serverDonatMultiplier.subscribe(value => {
        if (value > 1) {
            isShow = true;

            setTimeout(() => {
                isShow = false;
            }, 1000 * 30);
        }
    });

</script>
<div class="hudevo__playerinfo">
    <div class="regal-server-identity">
        <strong>REGAL RP</strong>
        {#if serverOnline!==null}<div class="regal-online">{serverOnline} online</div>{/if}
        {#if $isPlayer && Number.isSafeInteger($charUUID) && $charUUID>0}<div data-hud-static>#{ $charUUID }</div>{/if}
    </div>
    <div class="hudevo__weaponbox">
        <div class="hudevo__playerinfo_stars mb-5" class:newhud__hide={!$isPlayer}>
            {#if $charWanted > 0}
                {#each new Array(6) as e, i}
                    <div class="hudevoicon-star" in:fly={{ y: 10, duration: 50 * i }} class:active={i < $charWanted}></div>
                {/each}
            {/if}
        </div>
        {#if ammo > 0}
            <div class="hudevo__playerinfo_weapon hudevo__elementparams paramsright mb-5">
                <div class="hudevo__weapon_image" style="background-image: url('{document.cloud}inventoryItems/items/{weaponItemId}.png')"></div>
            </div>
            <div class="box-flex mb-5" class:newhud__hide={!$isPlayer}>
                {#if ammo > 0}
                    <div class="hudevo__playerinfo_white"><div class="hudevoicon-ammo"></div></div>
                    <div class="hudevo__playerinfo_ammo">{ammo}{#if clipSize > 0 && clipSize < 1000}/{clipSize}{/if}</div>
                {/if}
                <div class="hudevo__playerinfo_red">{itemsInfo[weaponItemId].Name}</div>
            </div>
        {/if}
    </div>
    {#if isShow}
        <div class="hudevo__playerinfo_donate" style="margin-right: -{SafeSone.x}px" in:fly={{ x: -50, duration: 500 }} out:fly={{ x: 50, duration: 250 }}></div>
    {/if}
</div>
<style>
.regal-server-identity {font-family:'Regal Inter',Inter,Arial,sans-serif;display:flex;flex-direction:column;align-items:flex-end;gap:5px;text-shadow:none;text-align:right;font-size:clamp(11px,.75vw,14px);color:#fff;font-weight:400;}
.regal-server-identity strong {font-weight:700;font-size:clamp(20px,1.3vw,25px);line-height:1.05;color:#fff;}
.regal-online {display:flex;align-items:center;gap:6px;}
.regal-online::before {content:"";width:6px;height:6px;border-radius:50%;background:#45c975;}
</style>
