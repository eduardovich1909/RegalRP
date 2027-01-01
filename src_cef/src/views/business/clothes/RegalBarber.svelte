<script>
    import RegalFittingShell from './RegalFittingShell.svelte';
    let {menuData,selectMenu,dictionaryData,selectDictionary,selectColor,selectColorHighlight,selectOpacity,colorsData,colorsHighlightData,isLoad,purchaseReady,priceType,refCategory=$bindable(),chooseMenu,chooseItem,chooseColor,chooseHighlight,chooseOpacity,getName,onBuy,onExit,camera}=$props();
    const categoryNames={Hair:'Прическа',Beard:'Борода',Eyebrows:'Брови',Body:'Волосы на груди',Eyes:'Линзы',Lips:'Помада',Palette:'Румяна',Makeup:'Макияж'};
    const palette=rows=>Array.isArray(rows)?rows.filter(c=>c&&Number.isInteger(c.gtaid)&&[c.r,c.g,c.b].every(v=>Number.isInteger(v)&&v>=0&&v<=255)&&Number.isFinite(c.a)&&c.a>=0&&c.a<=1):[];
    let primary=$derived(palette(colorsData));
    let highlight=$derived(palette(colorsHighlightData));
    let validChoice=$derived((!selectMenu.color||primary.some(c=>c.gtaid===selectColor))&&(!selectMenu.colorHighlight||highlight.some(c=>c.gtaid===selectColorHighlight))&&(!selectMenu.opacity||Number.isFinite(selectOpacity)&&selectOpacity>=0&&selectOpacity<=1));
</script>
<RegalFittingShell kind="barber" title="Барбершоп" action="Оплатить" {categoryNames} {menuData} {selectMenu} {dictionaryData} {selectDictionary} {priceType} {isLoad} {purchaseReady} {validChoice} bind:refCategory={refCategory} {chooseMenu} {chooseItem} {getName} {onBuy} {onExit} {camera}>
    {#if selectMenu.color&&primary.length}
        <div class="fit-variant fit-palettes">
            <h3>Основной цвет</h3>
            <div class="fit-colors">
                {#each primary as c (c.gtaid)}
                    <button type="button" class={selectColor===c.gtaid?"active":""} aria-label={'Цвет '+c.gtaid} aria-pressed={selectColor===c.gtaid} style:background={'rgba('+c.r+','+c.g+','+c.b+','+c.a+')'} disabled={isLoad} onclick={()=>chooseColor(c.gtaid)}></button>
                {/each}
            </div>
        </div>
    {/if}
    {#if selectMenu.colorHighlight&&highlight.length}
        <div class="fit-variant fit-palettes">
            <h3>Дополнительный цвет</h3>
            <div class="fit-colors">
                {#each highlight as c (c.gtaid)}
                    <button type="button" class={selectColorHighlight===c.gtaid?"active":""} aria-label={'Дополнительный цвет '+c.gtaid} aria-pressed={selectColorHighlight===c.gtaid} style:background={'rgba('+c.r+','+c.g+','+c.b+','+c.a+')'} disabled={isLoad} onclick={()=>chooseHighlight(c.gtaid)}></button>
                {/each}
            </div>
        </div>
    {/if}
    {#if selectMenu.opacity&&selectDictionary}
        <div class="fit-variant fit-opacity">
            <h3>Насыщенность <small>{Math.round(selectOpacity*100)}%</small></h3>
            <input aria-label="Насыщенность" type="range" min="0" max="1" step=".1" value={selectOpacity} disabled={isLoad} oninput={e=>chooseOpacity(Number(e.currentTarget.value))}/>
        </div>
    {/if}
</RegalFittingShell>
