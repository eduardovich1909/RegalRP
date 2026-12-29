<script>
    import { executeClient } from 'api/rage';
    export let type;
    export let subdata;
    $: businesses=Array.isArray(subdata)?subdata:[];
    const selectBusiness=index=>{if(Number.isInteger(index)&&index>=0&&index<businesses.length)executeClient("atmCB", type,index);};
</script>
<h1>Налог на бизнес</h1>
<p class="regal-atm-subtitle">Выберите бизнес для зачисления средств</p>
<div class="regal-atm-form regal-atm-business">
    {#if businesses.length===0}<div class="regal-atm-empty">Нет доступных бизнесов</div>{/if}
    {#each businesses as business,index}
        <button type="button" class="regal-atm-business-row" on:click={() => selectBusiness(index)}><span class="regal-atm-icon ic-store-fill" aria-hidden="true"></span><span>{business}</span><span aria-hidden="true">›</span></button>
    {/each}
    <button type="button" class="regal-atm-secondary" on:click={()=>executeClient("atmCB",2,0)}>Назад</button>
</div>
