<script>
    import HouseIcon from './house-icon.svelte';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup, executeClient}=propertyBridge();
    import { format } from 'api/formatter';
    export let snapshot;
    export let onSelectedViewHouse;
    export let onSelectedView;
    export let selectedId;
    let houseData,menuAccess,residentActions;
    $: ({houseData,menuAccess,residentActions}=snapshot);
    function onAction(text){
        if(!window.loaderData.delay('house.action',1.5))return;
        executeClientToGroup('house.action',text);
    }
    const money=value=>Number.isFinite(value)?'$ '+format('money',value):'—';
    const onOpenPark=()=>executeClientToGroup('house.openPark');
</script>
<button type="button" class="rh-back" data-keyboard-control aria-label="Назад к имуществу" onclick={onSelectedView} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><span>‹</span> Имущество</button>
<h2 class="rh-title">Дом №{selectedId}</h2>
<div class="rh-hero"><span class="rh-hero-icon"><HouseIcon kind="house"/></span><div class="rh-hero-copy">
    <small>{houseData.isOwner?'Личный':'Подселённый'}</small><small>Гос. стоимость</small><strong>{money(houseData.price)}</strong>
</div></div>
<div class="rh-group">
    {#if menuAccess.includes('lock')}<button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction ("openhouse")}><HouseIcon kind="lock"/><span>Открыть / закрыть</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('roommates')}<button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Residents')}><HouseIcon kind="people"/><span>Жильцы</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('upgrades')}<button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Upgrade')}><HouseIcon kind="tools"/><span>Улучшения дома</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('furniture')}<button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Furniture')}><HouseIcon kind="box"/><span>Мебель</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('inPark')}<button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onOpenPark}><HouseIcon kind="parking"/><span>Выбор парковки</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    <button type="button" data-keyboard-control class="rh-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>executeClient('gps.pointDefault','house',selectedId)}><HouseIcon kind="pin"/><span>Показать на карте</span><span class="rh-chevron" aria-hidden="true">›</span></button>
</div>
{#if menuAccess.includes('removeall')||menuAccess.includes('leavehouse')||menuAccess.includes('sell')&&Number.isFinite(houseData.sellPrice)}
<div class="rh-group rh-danger-group">
    {#if menuAccess.includes('removeall')}<button type="button" data-keyboard-control class="rh-row rh-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction('removeall')}><span>Выгнать посетителей</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('leavehouse')}<button type="button" data-keyboard-control class="rh-row rh-danger" disabled={!residentActions['$self']?.includes('leave')} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction ("leavehouse")}><span>Выселиться</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
    {#if menuAccess.includes('sell')&&Number.isFinite(houseData.sellPrice)}<button type="button" data-keyboard-control class="rh-row rh-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction('sell')}><span>Продать за {money(houseData.sellPrice)}</span><span class="rh-chevron" aria-hidden="true">›</span></button>{/if}
</div>
{/if}
