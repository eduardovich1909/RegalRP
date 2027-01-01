<script>
    import { houseType } from 'json/realEstate.js'
    import { realtyMoney } from '../money.js'
    import RealtyIcon from './RealtyIcon.svelte'
    export let houseData;
    export let onSelectData;
    export let sortType = [0];
    export let onSortTypeChange;

    const addSort = (index) => {
        onSortTypeChange(sortType.includes(index) ? sortType.filter(type => type !== index) : [...sortType, index]);
    }

    $: sortData = houseData.filter(el => sortType.includes(el[1]));
</script>
<div class="regal-realty-filters" aria-label="Класс недвижимости">
    {#each houseType as name,index}
        {#if name!=="Парковка"}<button type="button" class:active={sortType.includes(index)} aria-pressed={sortType.includes(index)} on:click={()=>addSort(index)}>{name}</button>{/if}
    {/each}
</div>
{#if sortData.length}
    <div class="regal-realty-grid">
        {#each sortData as house}
            <button type="button" class="regal-realty-card" on:click={()=>onSelectData(house,"house")}>
                <span class="regal-realty-card-top"><small>№ {house[0]}</small><span class="regal-realty-chevron" aria-hidden="true">›</span></span>
                <span class="regal-realty-card-art"><RealtyIcon/></span>
                <span class="regal-realty-card-bottom"><span>{houseType[house[1]]}</span><strong>{realtyMoney(house[2])}</strong></span>
            </button>
        {/each}
    </div>
{:else}
    <div class="regal-realty-empty"><span class="regal-realty-card-art"><RealtyIcon/></span><h3>Нет подходящих домов</h3><p>Выберите другой класс недвижимости.</p></div>
{/if}
