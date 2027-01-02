<script>
    export let onSelectedView;
    export let selectedId;
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup, executeClient, executeClientAsyncToGroup}=propertyBridge();
    import { addListernEvent } from 'api/functions';
    import { charUUID } from 'store/chars';
    import { onMount,onDestroy } from 'svelte';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import Menu from './menu.svelte';
    import Stocks from './stock/index.svelte';
    import Orders from './orders/index.svelte';
    import Stats from './stats.svelte';
    import TopClients from './topclients.svelte';
    import TopOrders from './toporders.svelte';
    const viewsBusiness={Menu,Stocks,Orders,Stats,TopClients,TopOrders};
    let status='loading',selectedViewBusiness='Menu',destroyed=false,generation=0,timeout;
    function load(){status='loading';generation++;clearTimeout(timeout);timeout=setTimeout(()=>{if(!destroyed&&status==='loading')status='error';},8000);executeClientToGroup('business.load',selectedId);}
    async function read(){const seq=++generation;try{const data=JSON.parse(await executeClientAsyncToGroup('business.getStats'));if(destroyed||seq!==generation)return;if(data?.id!==selectedId||data?.scope!==$charUUID)return;clearTimeout(timeout);status='ready';}catch{if(!destroyed&&seq===generation){clearTimeout(timeout);status='error';}}}
    function onSelectedViewBusiness(view){if(status==='ready'&&Object.hasOwn(viewsBusiness,view))selectedViewBusiness=view;}
    addListernEvent('phoneBusinessInit',read);onMount(load);
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);executeClient('client.phone.business.close');});
</script>
{#if status==='loading'}<div class="rp-empty" role="status">Загрузка бизнеса…</div>
{:else if status==='error'}<div class="rp-empty" role="status">Не удалось загрузить бизнес<button type="button" data-keyboard-control class="rp-action" onclick={load} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button></div>
{:else}<svelte:component this={viewsBusiness[selectedViewBusiness]} {onSelectedView} {selectedId} {onSelectedViewBusiness}/>{/if}
