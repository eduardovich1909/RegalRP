<script>
    import {caseCoverArt} from './case-cover-art.mjs';
    import rb from '../../assets/images/big-redbucks.png';
    import cash from '../../assets/images/money.png';
    import './case-cover-art.css';
    export let image='';
    $: cover=caseCoverArt(image);
    const local=(path)=>path==='store/big-redbucks.png'?rb:path==='store/money.png'?cash:
        window.regalAssets?.has(path)?document.cloud+path:null;
</script>
{#if cover}
    <div class="regal-case-symbol regal-case-illustration" data-theme={cover.theme} data-family={cover.family}
         style:--case-accent={cover.accent} style:--case-tint={cover.tint} aria-hidden="true">
        <div class="regal-cover-atmosphere"></div>
        <div class="regal-cover-scene"></div>
        <div class="regal-cover-stage"></div>
        {#each cover.layers as layer}
            {@const src=local(layer.path)}
            {#if src}
                <img class="regal-cover-prop" src={src} alt="" draggable="false"
                     data-asset={layer.path}
                     style:left={layer.x+'%'} style:top={layer.y+'%'} style:width={layer.w+'%'} style:height={layer.h+'%'}
                     style:--art-rotation={layer.rotation+'deg'} style:opacity={layer.opacity}/>
            {/if}
        {/each}
        <div class="regal-cover-vignette"></div>
        <div class="regal-cover-index">{String(cover.caseId+1).padStart(2,'0')}</div>
        <i class="regal-cover-edge"></i>
    </div>
{:else}
    <div class="regal-case-symbol regal-case-illustration regal-cover-unavailable" aria-hidden="true"><span>Обложка недоступна</span></div>
{/if}
