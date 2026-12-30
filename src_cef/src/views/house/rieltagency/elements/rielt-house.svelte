<script>
    import { houseType } from 'json/realEstate.js'
    import { format } from 'api/formatter'
    export let houseData;
    export let onSelectData;

    let sortType = [
        0
    ]

    const addSort = (index) => {        
        const i = sortType.findIndex(a => a == index);

        if (i != -1)        
            sortType.splice(i, 1); 
        else 
            sortType.push (index);
        
        sortType = sortType;
    }

    const filterCheck = (type, data) => {
        return data.includes (type);
    }

    let sortData = [];
    $: if (sortType || houseData)
        sortData = houseData.filter(el => filterCheck(el[1], sortType))
</script>
<div class="regal-realty-catalog-head"><div><h2>Дома</h2><p>Выберите класс недвижимости</p></div><span>{sortData.length} объектов</span></div>
<div class="regal-realty-filters">
    {#each houseType as name,index}
        {#if name!=="Парковка"}<button type="button" class:active={sortType.includes(index)} aria-pressed={sortType.includes(index)} on:click={()=>addSort(index)}>{name}</button>{/if}
    {/each}
</div>
{#if sortData.length}
    <div class="regal-realty-grid">
        {#each sortData as house}
            <button type="button" class="regal-realty-card" on:click={()=>onSelectData(house,"house")}>
                <span class="regal-realty-card-top"><small>№ {house[0]}</small><span class="regal-realty-status">В продаже</span></span>
                <span class="regal-realty-card-art houseicon-house"></span>
                <span class="regal-realty-card-bottom"><span>{houseType[house[1]]}</span><strong>${format("money",house[2])}</strong><small>Государственная цена</small></span>
            </button>
        {/each}
    </div>
{:else}
    <div class="regal-realty-empty"><span class="houseicon-house"></span><h3>Нет подходящих домов</h3><p>Выберите другой класс недвижимости.</p></div>
{/if}
