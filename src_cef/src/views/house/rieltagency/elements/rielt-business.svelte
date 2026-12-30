<script>
    import { businessType } from 'json/realEstate.js'
    import { format } from 'api/formatter'
    export let businessData;
    export let onSelectData;
</script>
<div class="regal-realty-catalog-head"><div><h2>Бизнесы</h2><p>Доступные коммерческие объекты</p></div><span>{businessData.length} объектов</span></div>
{#if businessData.length}
    <div class="regal-realty-grid">
        {#each businessData as business}
            <button type="button" class="regal-realty-card" on:click={()=>onSelectData(business,"business")}>
                <span class="regal-realty-card-top"><small>№ {business[0]}</small><span class="regal-realty-status">В продаже</span></span>
                <span class="regal-realty-card-art"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9h18l-2-5H5L3 9Zm1 0v11h16V9M8 20v-6h5v6M3 9v1a3 3 0 0 0 6 0 3 3 0 0 0 6 0 3 3 0 0 0 6 0V9"/></svg></span>
                <span class="regal-realty-card-bottom"><span>{businessType[business[1]]}</span><strong>${format("money",business[2])}</strong><small>Государственная цена</small></span>
            </button>
        {/each}
    </div>
{:else}<div class="regal-realty-empty"><span class="regal-realty-shop-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9h18l-2-5H5L3 9Zm1 0v11h16V9M8 20v-6h5v6M3 9v1a3 3 0 0 0 6 0 3 3 0 0 0 6 0 3 3 0 0 0 6 0V9"/></svg></span><h3>Нет бизнесов в продаже</h3></div>{/if}
