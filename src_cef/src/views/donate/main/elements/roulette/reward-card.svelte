<script>
    import {tick} from 'svelte';
    import {caseRewardVisual,exactCatalogueItem} from './case-reward-art.mjs';
    import {itemsInfo} from 'json/itemsInfo.js';
    import RewardIllustration from './reward-illustration.svelte';
    let {value,artId='reward'}=$props();
    let glyph=$state(null),glyphMissing=$state(false);
    let art=$derived(caseRewardVisual(value,window.regalAssets,document.cloud,id=>itemsInfo[id],name=>exactCatalogueItem(itemsInfo,name)));
    let color=$derived(['blue','yellow','pink','red','white'].includes(value?.color)?value.color:'white');
    $effect(()=>{
        const icon=art.icon;
        if(icon)verifyGlyph(icon);
        else glyphMissing=false;
    });
    async function verifyGlyph(icon){
        glyphMissing=false;await tick();
        if(art.icon!==icon||!glyph)return;
        const content=getComputedStyle(glyph,'::before').content;
        glyphMissing=!content||content==='none'||content==='normal'||content==='""';
    }
</script>
<article class="newdonate__roulette-element regal-case-reward" data-rarity={color} title={value?.title||art.title}>
    <div class={'regal-case-reward-visual'+(art.couponModel?' regal-case-coupon':'')}>
        {#if art.src}
            <div class="roulette-element__img" style:background-image={'url("'+art.src+'")'} role="img" aria-label={art.title}></div>
            {#if art.couponModel}<span class="regal-coupon-model" title={'Купон на транспорт: '+art.couponModel}>Купон</span>{/if}
        {:else if art.icon&&!glyphMissing}
            <span bind:this={glyph} class="regal-case-item-glyph {art.icon}" aria-hidden="true"></span>
        {:else}
            <RewardIllustration kind={art.kind} title={art.title} {artId}/>
        {/if}
        <span class="regal-case-rarity-mark" aria-hidden="true"></span>
    </div>
    <div class="regal-case-reward-caption">
        <strong>{art.title}</strong>
        {#if art.description}<small>{art.description}</small>{/if}
        {#if art.fallback||glyphMissing}<small class="regal-case-reward-missing">Нет изображения</small>{/if}
    </div>
</article>
