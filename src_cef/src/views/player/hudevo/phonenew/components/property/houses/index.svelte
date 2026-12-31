<script>
    export let selectedId;
    export let onSelectedView;
    import { executeClientToGroup, executeClient, executeClientAsyncToGroup } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { charUUID } from 'store/chars';
    import { onMount,onDestroy } from 'svelte';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import Menu from './menu.svelte';
    import Upgrade from './upgrade.svelte';
    import Furniture from './furniture.svelte';
    import Residents from './resident.svelte';
    const viewsHouse={Menu,Upgrade,Furniture,Residents};
    let selectedViewHouse='Menu',status='loading',destroyed=false,generation=0,timeout;
    function load(){status='loading';generation++;clearTimeout(timeout);timeout=setTimeout(()=>{if(!destroyed&&status==='loading')status='error';},8000);executeClientToGroup('house.load',selectedId);}
    async function read(){const seq=++generation;try{const data=JSON.parse(await executeClientAsyncToGroup('house.houseData'));if(destroyed||seq!==generation)return;if(data?.id!==selectedId||data?.scope!==$charUUID||typeof data.isOwner!=='boolean')return;clearTimeout(timeout);status='ready';}catch{if(!destroyed&&seq===generation){clearTimeout(timeout);status='error';}}}
    function onSelectedViewHouse(view){if(status==='ready'&&Object.hasOwn(viewsHouse,view))selectedViewHouse=view;}
    addListernEvent('phoneHouseInit',read);
    onMount(load);
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);executeClient('client.phone.house.close');});
</script>
{#if status==='loading'}<div class="rp-empty" role="status">Загрузка дома…</div>
{:else if status==='error'}<div class="rp-empty" role="status">Не удалось загрузить дом<button type="button" data-keyboard-control class="rp-action" onclick={load} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button></div>
{:else}<svelte:component this={viewsHouse[selectedViewHouse]} {onSelectedView} {selectedId} {onSelectedViewHouse}/>{/if}
