<script>
    import { businessType } from 'json/realEstate.js'
    import { realtyMoney } from '../money.js'
    import RealtyIcon from './RealtyIcon.svelte'
    export let businessData;
    export let onSelectData;
</script>
{#if businessData.length}
    <div class="regal-realty-grid regal-realty-business-grid">
        {#each businessData as business}
            <button type="button" class="regal-realty-card" on:click={()=>onSelectData(business,"business")}>
                <span class="regal-realty-card-top"><small>№ {business[0]}</small><span class="regal-realty-chevron" aria-hidden="true">›</span></span>
                <span class="regal-realty-card-art"><RealtyIcon type="business"/></span>
                <span class="regal-realty-card-bottom"><span>{businessType[business[1]]}</span><strong>{realtyMoney(business[2])}</strong></span>
            </button>
        {/each}
    </div>
{:else}<div class="regal-realty-empty"><span class="regal-realty-card-art"><RealtyIcon type="business"/></span><h3>Нет бизнесов в продаже</h3></div>{/if}
