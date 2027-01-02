<script>
    import {currencyRewardText} from 'api/regal-currency.mjs';
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import VehicleTitle from "components/VehicleTitle.svelte";
    import {tick} from 'svelte';
    import {caseRewardVisual,exactCatalogueItem,thematicRewardKey} from './case-reward-art.mjs';
    import {itemsInfo} from 'json/itemsInfo.js';
    import RewardIllustration from './reward-illustration.svelte';
    import art_cash from './reward-art/cash.png';
    import art_vip_gold from './reward-art/vip-gold.png';
    import art_vip_platinum from './reward-art/vip-platinum.png';
    import art_hookah from './reward-art/hookah.png';
    import art_license_heli from './reward-art/license-heli.png';
    import art_license_plane from './reward-art/license-plane.png';
    import art_license_medic from './reward-art/license-medic.png';
    import art_sim from './reward-art/sim.png';
    import art_coupon from './reward-art/coupon.png';
    import art_knife from './reward-art/knife.png';
    import art_bat from './reward-art/bat.png';
    import art_golf from './reward-art/golf.png';
    import art_flare from './reward-art/flare.png';
    import art_exp from './reward-art/exp.png';
    const themedAssets=Object.freeze({'cash':art_cash,'vip-gold':art_vip_gold,'vip-platinum':art_vip_platinum,'hookah':art_hookah,'license-heli':art_license_heli,'license-plane':art_license_plane,'license-medic':art_license_medic,'sim':art_sim,'coupon':art_coupon,'knife':art_knife,'bat':art_bat,'golf':art_golf,'flare':art_flare,'exp':art_exp});
    let {value,artId='reward'}=$props();
    let glyph=$state(null),glyphMissing=$state(false);
    let art=$derived(caseRewardVisual(value,window.regalAssets,document.cloud,id=>itemsInfo[id],name=>exactCatalogueItem(itemsInfo,name)));
    let theme=$derived(thematicRewardKey(art,value,name=>exactCatalogueItem(itemsInfo,name)));
    let color=$derived(['blue','yellow','pink','red','white'].includes(value?.color)?value.color:'white');
    $effect(()=>{
        const icon=art.icon;
        if(icon&&!theme)verifyGlyph(icon);
        else glyphMissing=false;
    });
    async function verifyGlyph(icon){
        glyphMissing=false;await tick();
        if(art.icon!==icon||!glyph)return;
        const content=getComputedStyle(glyph,'::before').content;
        glyphMissing=!content||content==='none'||content==='normal'||content==='""';
    }
</script>
<article class="newdonate__roulette-element regal-case-reward" data-rarity={color} title={(art.kind==='rb'?currencyRewardText(art.title):art.title)+(art.isRL?" · RL":"")+(art.description?" | "+art.description:"")}>
    <div class={'regal-case-reward-visual'+(art.couponModel?' regal-case-coupon':'')}>
        {#if theme==='rb'}
            <CurrencyIcon variant="art" size="100%" class="regal-reward-render" kind="rb" label="Regal Coins"/>
        {:else if theme&&themedAssets[theme]}
            <img class="regal-reward-render" data-kind={theme} src={themedAssets[theme]} alt={art.title} draggable="false"/>
            {#if art.couponModel}<span class="regal-coupon-model" title={'Купон на транспорт: '+(art.vehicleName??art.couponModel)+(art.isRL?' · RL':'')}>Купон</span>{/if}
        {:else if art.src}
            <div class="roulette-element__img" style:background-image={'url("'+art.src+'")'} role="img" aria-label={art.title}></div>
            {#if art.couponModel}<span class="regal-coupon-model" title={'Купон на транспорт: '+(art.vehicleName??art.couponModel)+(art.isRL?' · RL':'')}>Купон</span>{/if}
        {:else if art.icon&&!glyphMissing}
            <span bind:this={glyph} class="regal-case-item-glyph {art.icon}" aria-hidden="true"></span>
        {:else}
            <RewardIllustration kind={art.kind} title={art.title} {artId}/>
        {/if}
        <span class="regal-case-rarity-mark" aria-hidden="true"></span>
    </div>
    <div class="regal-case-reward-caption">
        <strong><VehicleTitle name={art.kind==='rb'?currencyRewardText(art.title):art.title} isRL={art.isRL}/></strong>
        {#if art.description}<small>{art.kind==='rb'?currencyRewardText(art.description):art.description}</small>{/if}
        {#if !theme&&(art.fallback||glyphMissing)}<small class="regal-case-reward-missing">Нет изображения</small>{/if}
    </div>
</article>
