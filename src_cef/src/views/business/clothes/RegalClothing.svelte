<script>
    import RegalFittingShell from './RegalFittingShell.svelte';
    let {menuData,selectMenu,dictionaryData,selectDictionary,selectTexture,isLoad,purchaseReady,priceType,refCategory=$bindable(),chooseMenu,chooseItem,chooseTexture,getName,onBuy,onExit,camera}=$props();
    const categoryNames={Tops:'Верхняя одежда',Undershort:'Нижняя одежда',Legs:'Штаны',Shoes:'Обувь',Hat:'Головные уборы',Glasses:'Очки',Masks:'Маски',Accessories:'Аксессуары',Bugs:'Рюкзаки',Torsos:'Перчатки',Watches:'Часы',Bracelets:'Браслеты',Ears:'Серьги',BodyArmors:'Бронежилеты',Decals:'Декали'};
    let textures=$derived(Array.isArray(selectDictionary?.Textures)?[...new Set(selectDictionary.Textures)]:[]);
    let validChoice=$derived(textures.includes(selectTexture));
</script>
<RegalFittingShell kind="clothing" title="Магазин одежды" {categoryNames} {menuData} {selectMenu} {dictionaryData} {selectDictionary} {priceType} {isLoad} {purchaseReady} {validChoice} bind:refCategory={refCategory} {chooseMenu} {chooseItem} {getName} {onBuy} {onExit} {camera}>
    {#if textures.length}
        <div class="fit-variant">
            <h3>Варианты <small>{validChoice?textures.indexOf(selectTexture)+1:'—'} / {textures.length}</small></h3>
            <div class="fit-textures">
                {#each textures as id,index (id)}
                    <button id={'texture_'+id} type="button" class={selectTexture===id?"active":""} aria-pressed={selectTexture===id} disabled={isLoad} onclick={()=>chooseTexture(id)}>{index+1}</button>
                {/each}
            </div>
        </div>
    {/if}
</RegalFittingShell>
