<script>
    import PropertyIcon from '../icon.svelte';
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    export let onMainPage;
    import { format } from 'api/formatter'
    export let selectedId;


    import {propertyBridge} from "api/property-rage";
    const {executeClient, executeClientAsyncToGroup, executeClientToGroup}=propertyBridge();
    import { addListernEvent, hasJsonStructure } from "api/functions";

    let stats = {};
    let isOrder = false;
    let isProductList = false;

    const updateData = () => {
        executeClientAsyncToGroup("business.getStats").then((result) => {
            if (hasJsonStructure(result))
                {const parsed=JSON.parse(result);stats=parsed&&typeof parsed==='object'&&!Array.isArray(parsed)?parsed:{};}
        });
        executeClientAsyncToGroup("business.getOrders").then((result) => {
            if (hasJsonStructure(result)) {
                result = JSON.parse(result);
                isOrder = Array.isArray(result)&&result.length>0;
            }
        });

        executeClientAsyncToGroup("business.getProducts").then((result) => {
            if (hasJsonStructure(result)) {
                result = JSON.parse(result);
                isProductList = Array.isArray(result)&&result.length>1;
            }
        });
    }
    updateData ();
    addListernEvent ("phoneBusinessUpdate", updateData);

    export let onSelectedViewBusiness;
    export let onSelectedView;

    const onSell = () => {
        if (!window.loaderData.delay ("business.sell", 1.5))
            return;

        executeClientToGroup ("business.sell")
    }
    const money=value=>Number.isFinite(value)?'$ '+format('money',value):'—';
    $: profit=Number.isFinite(stats.pribil)&&Number.isFinite(stats.zatratq)?Math.round(stats.pribil-stats.zatratq):null;
</script>
<div class="rp-detail-list">
    <div class="rp-detail-hero rp-business-hero"><small>На счету</small><strong>{money(stats.cash)}</strong><div class="rp-profit"><span>Прибыль сегодня</span><b class:positive={profit!==null&&profit>0} class:negative={profit!==null&&profit<0}>{profit===null?'—':(profit>0?'+ ':profit<0?'− ':'')+money(Math.abs(profit))}</b></div></div>
    <button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewBusiness('Stocks')}><PropertyIcon kind="box"/><span>Склад</span><span class="rp-chevron">›</span></button>
    {#if isOrder}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewBusiness('Orders')}><PropertyIcon kind="box"/><span>Активные заказы</span><span class="rp-chevron">›</span></button>{/if}
    <button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewBusiness('Stats')}><PropertyIcon kind="chart"/><span>Статистика за месяц</span><span class="rp-chevron">›</span></button>
    {#if isProductList}<button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewBusiness('TopOrders')}><PropertyIcon kind="chart"/><span>Рейтинг покупок</span><span class="rp-chevron">›</span></button>{/if}
    <button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectedViewBusiness('TopClients')}><PropertyIcon kind="people"/><span>Рейтинг покупателей</span><span class="rp-chevron">›</span></button>
    <button type="button" data-keyboard-control class="rp-action rp-action-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>executeClient('gps.pointDefault','biz',selectedId)}><PropertyIcon kind="pin"/><span>Показать на карте</span><span class="rp-chevron">›</span></button>
    {#if Number.isFinite(stats.sellPrice)}<button type="button" data-keyboard-control class="rp-action rp-danger" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onSell}>Продать за {money(stats.sellPrice)}</button>{/if}
</div>
