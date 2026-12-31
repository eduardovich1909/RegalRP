<script>
    import PropertyIcon from '../icon.svelte';
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { executeClientToGroup, executeClient, executeClientAsyncToGroup } from 'api/rage'
    import { format } from 'api/formatter'
    import { hasJsonStructure } from "api/functions";

    let menuAccess = []
    executeClientAsyncToGroup("house.getStats").then((result) => {
        if (hasJsonStructure(result))
            {const parsed=JSON.parse(result);menuAccess=Array.isArray(parsed)?parsed:[];}
    });

    let houseData = {}
    executeClientAsyncToGroup("house.houseData").then((result) => {
        if (hasJsonStructure(result))
            {const parsed=JSON.parse(result);houseData=parsed&&typeof parsed==='object'&&!Array.isArray(parsed)?parsed:{};}
    });

    let residentsCount = 0;
    executeClientAsyncToGroup("house.residentsData").then((result) => {
        if (hasJsonStructure(result)) {
            result = JSON.parse(result);
            residentsCount = result&&typeof result==='object'?Object.keys(result).length:0;
        }
    });

    const onAction = (text) => {
        if (!window.loaderData.delay ("house.action", 1.5))
            return;

        executeClientToGroup ("house.action", text)
    }

    const onOpenPark = () => {
        executeClientToGroup ("house.openPark");
    }

    const money=value=>Number.isFinite(value)?'$ '+format("money",value):'—';
    export let onSelectedViewHouse;
    export let onSelectedView;
    export let selectedId;
</script>
<div class="rp-detail-list">
    <div class="rp-detail-hero"><span class="rp-art"><PropertyIcon kind="house"/></span><div class="rp-copy">
        <small>{houseData.isOwner===true?'Личный':houseData.isOwner===false?'Подселённый':'—'}</small><small>Гос. стоимость</small><strong>{money(houseData.price)}</strong>
    </div></div>
    {#if menuAccess.includes('lock')}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction ("openhouse")}><PropertyIcon kind="lock"/><span>Открыть / закрыть</span><span class="rp-chevron">›</span></button>{/if}
    {#if menuAccess.includes('roommates')&&residentsCount>0}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Residents')}><PropertyIcon kind="people"/><span>Жильцы</span><span class="rp-chevron">›</span></button>{/if}
    {#if menuAccess.includes('upgrades')}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Upgrade')}><PropertyIcon kind="tools"/><span>Улучшения дома</span><span class="rp-chevron">›</span></button>{/if}
    {#if menuAccess.includes('furniture')}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewHouse('Furniture')}><PropertyIcon kind="box"/><span>Мебель</span><span class="rp-chevron">›</span></button>{/if}
    {#if menuAccess.includes('inPark')}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onOpenPark}><PropertyIcon kind="parking"/><span>Выбор парковки</span><span class="rp-chevron">›</span></button>{/if}
    <button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>executeClient('gps.pointDefault','house')}><PropertyIcon kind="pin"/><span>Показать на карте</span><span class="rp-chevron">›</span></button>
    {#if menuAccess.includes('removeall')}<button type="button" data-keyboard-control class="rp-action rp-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction('removeall')}>Выгнать посетителей</button>{/if}
    {#if menuAccess.includes('leavehouse')}<button type="button" data-keyboard-control class="rp-action rp-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction ("leavehouse")}>Выселиться</button>{/if}
    {#if menuAccess.includes('sell')&&Number.isFinite(houseData.sellPrice)}<button type="button" data-keyboard-control class="rp-action rp-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onAction('sell')}>Продать за {money(houseData.sellPrice)}</button>{/if}
</div>
