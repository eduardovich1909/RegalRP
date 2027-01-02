<script>
    import {tick} from 'svelte';
    import {caseRewardVisual,exactCatalogueItem} from './case-reward-art.mjs';
    import {itemsInfo} from 'json/itemsInfo.js';
    export let value;
    let glyph=null,glyphMissing=false;
    $: art=caseRewardVisual(value,window.regalAssets,document.cloud,id=>itemsInfo[id],name=>exactCatalogueItem(itemsInfo,name));
    $: if(art.icon)verifyGlyph(art.icon);
    async function verifyGlyph(icon){glyphMissing=false;await tick();if(art.icon!==icon||!glyph)return;const content=getComputedStyle(glyph,'::before').content;glyphMissing=!content||content==='none'||content==='normal'||content==='\"\"';}
    $: color=['blue','yellow','pink','red','white'].includes(value?.color)?value.color:'white';
</script>
<article class="newdonate__roulette-element regal-case-reward" data-rarity={color} data-vip-tier={art.kind==='vip'?art.title.split(' ').at(-1).toLowerCase():undefined} title={value?.title||art.title}>
    <div class="regal-case-reward-visual">
        {#if art.src}
            <div class="roulette-element__img" style:background-image={'url("'+art.src+'")'} role="img" aria-label={art.title}></div>
        {:else if art.icon&&!glyphMissing}
            <span bind:this={glyph} class="regal-case-item-glyph {art.icon}" aria-hidden="true"></span>
        {:else}
            <svg class="regal-case-reward-symbol" data-kind={art.kind} viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                {#if art.kind==='exp'}
                    <path d="M24 5 29 17l13 1-10 9 3 13-11-7-11 7 3-13-10-9 13-1z"/><path d="M24 18v11m-5-5h10"/>
                {:else if art.kind==='cash'}
                    <rect x="5" y="12" width="38" height="24" rx="5"/><path d="M9 19a5 5 0 0 0 5-3m25 3a5 5 0 0 1-5-3M9 29a5 5 0 0 1 5 3m25-3a5 5 0 0 0-5 3"/><path d="M27 20c-1-2-7-2-7 1s8 2 8 5-6 4-8 1m4-10v14"/>
                {:else if art.kind==='rb'}
                    <path d="m24 4 17 10v20L24 44 7 34V14z"/><circle cx="24" cy="24" r="10"/><path d="M20 29V19h5a3 3 0 0 1 0 6h-5m5 0 4 4"/>
                {:else if art.kind==='vip'}
                    <path d="M7 17 14 8h20l7 9-17 23zM7 17h34M14 8l10 32L34 8"/>
                {:else if art.kind==='license-heli'}
                    <rect x="5" y="8" width="38" height="32" rx="5"/><path d="M13 17h22M24 17v6m-6 8h13a4 4 0 0 0 0-8h-9l-5 4H9m9 4-3 5m15-5 3 5"/>
                {:else if art.kind==='license-plane'}
                    <rect x="5" y="8" width="38" height="32" rx="5"/><path d="M24 14v20M24 18l-13 8v3l13-4 13 4v-3l-13-8m0 12-5 4 5-2 5 2z"/>
                {:else if art.kind==='license-medic'}
                    <rect x="5" y="8" width="38" height="32" rx="5"/><path d="M20 16h8v5h5v6h-5v6h-8v-6h-5v-6h5z"/>
                {:else if art.kind==='sim'}
                    <path d="M14 5h13l10 10v25H14z"/><rect x="19" y="20" width="13" height="14" rx="3"/><path d="M25 20v14m-6-7h13"/>
                {:else}
                    <path d="m24 7 16 9v17l-16 9-16-9V16zM8 16l16 9 16-9M24 25v17M16 11l16 9"/><path d="M21 18a3 3 0 1 1 5 2l-2 2m0 3h.1"/>
                {/if}
            </svg>
        {/if}
    </div>
    <div class="regal-case-reward-caption">
        <strong>{art.title}</strong>
        {#if art.description}<small>{art.description}</small>{/if}
        {#if art.fallback||glyphMissing}<small class="regal-case-reward-missing">Нет изображения</small>{/if}
    </div>
    <span class="regal-case-rarity-mark" aria-hidden="true"></span>
</article>
