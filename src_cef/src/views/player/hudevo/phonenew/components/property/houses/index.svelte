<script>
    export let selectedId;
    export let onSelectedView;
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup, executeClient, executeClientAsyncToGroup}=propertyBridge();
    import { addListernEvent } from 'api/functions';
    import { charUUID } from 'store/chars';
    import { onMount,onDestroy } from 'svelte';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import Menu from './menu.svelte';
    import Upgrade from './upgrade.svelte';
    import Furniture from './furniture.svelte';
    import Residents from './resident.svelte';
    import './house-management.sass';
    let selectedViewHouse='Menu',status='loading',destroyed=false,generation=0,timeout,snapshot=null;
    const validObject=x=>!!x&&typeof x==='object'&&!Array.isArray(x);
    function load(){
        status='loading';snapshot=null;selectedViewHouse='Menu';generation++;clearTimeout(timeout);
        timeout=setTimeout(()=>{if(!destroyed&&status==='loading')status='error';},8000);
        executeClientToGroup('house.load',selectedId);
    }
    function reloadHouse(){
        // Clear the exact native scope and release any parking lock before requesting fresh offers.
        executeClient('client.phone.house.close');load();
    }
    async function read(){
        const seq=++generation;
        try{
            const data=JSON.parse(await executeClientAsyncToGroup('house.snapshot'));
            if(destroyed||seq!==generation)return;
            if(data?.houseData?.id!==selectedId||data?.houseData?.scope!==$charUUID||typeof data.houseData.isOwner!=='boolean')return;
            if(!Array.isArray(data.menuAccess)||!validObject(data.residentsData)||!validObject(data.residentActions)||!Array.isArray(data.upgradeActions)||!Number.isSafeInteger(data.revision))throw Error('Invalid house snapshot');
            clearTimeout(timeout);snapshot=data;status='ready';
            if((selectedViewHouse==='Residents'&&!data.menuAccess.includes('roommates'))||
               (selectedViewHouse==='Upgrade'&&!data.menuAccess.includes('upgrades'))||
               (selectedViewHouse==='Furniture'&&!data.menuAccess.includes('furniture')))selectedViewHouse='Menu';
        }catch{if(!destroyed&&seq===generation){clearTimeout(timeout);snapshot=null;status='error';}}
    }
    function onSelectedViewHouse(view){
        if(status!=='ready'||snapshot.houseData.scope!==$charUUID)return;
        if(view==='Menu'||(view==='Upgrade'&&snapshot.menuAccess.includes('upgrades'))||
            (view==='Residents'&&snapshot.menuAccess.includes('roommates'))||
            (view==='Furniture'&&snapshot.menuAccess.includes('furniture')))selectedViewHouse=view;
    }
    $: if(status==='ready'&&snapshot?.houseData.scope!==$charUUID){snapshot=null;status='error';generation++;}
    addListernEvent('phoneHouseInit',read);
    onMount(load);
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);executeClient('client.phone.house.close');});
</script>
{#if status!=='ready'}
    <button type="button" class="rh-back" data-keyboard-control aria-label="Назад к имуществу" onclick={onSelectedView} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><span>‹</span> Имущество</button>
    <h2>Дом №{selectedId}</h2>
    {#if status==='loading'}<div class="rp-empty" role="status">Загрузка дома…</div>
    {:else}<div class="rp-empty" role="status">Не удалось загрузить дом<button type="button" data-keyboard-control class="rp-action" onclick={load} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button></div>{/if}
{:else if selectedViewHouse==='Menu'}<Menu {snapshot} {onSelectedView} {selectedId} {onSelectedViewHouse}/>
{:else if selectedViewHouse==='Residents'}<Residents {snapshot} {selectedId} {onSelectedViewHouse} {reloadHouse}/>
{:else if selectedViewHouse==='Upgrade'}<Upgrade {snapshot} {selectedId} {onSelectedViewHouse}/>
{:else if selectedViewHouse==='Furniture'}<Furniture {onSelectedViewHouse}/>{/if}
