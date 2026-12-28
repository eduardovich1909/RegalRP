<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    export let onMainPage;
    import { format } from 'api/formatter'
    export let selectedId;


    import { executeClient, executeClientAsyncToGroup, executeClientToGroup } from "api/rage";
    import { addListernEvent, hasJsonStructure } from "api/functions";

    let stats = {};
    let isOrder = false;
    let isProductList = false;

    const updateData = () => {
        executeClientAsyncToGroup("business.getStats").then((result) => {
            if (hasJsonStructure(result))
                stats = JSON.parse(result);
        });
        executeClientAsyncToGroup("business.getOrders").then((result) => {
            if (hasJsonStructure(result)) {
                result = JSON.parse(result);
                isOrder = result.length > 0;
            }
        });

        executeClientAsyncToGroup("business.getProducts").then((result) => {
            if (hasJsonStructure(result)) {
                result = JSON.parse(result);
                isProductList = result.length > 1;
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
    import { fade } from 'svelte/transition'
</script>
<div class="newphone__rent_list" in:fade>
    <div class="newphone__rent_none hover">
        <div class="box-column">
            <div class="box-flex">
                <div class="violet">{translateText('player2', 'Бизнес')} #{selectedId}</div>
            </div>
            <div class="gray">{translateText('player2', 'Прибыль сегодня')}: <div class="green">${format("money", Math.round(stats.pribil - stats.zatratq))}</div></div>
            <div class="gray mt-5">{translateText('player2', 'На счету')}: <div class="green">${format("money", stats.cash)}</div></div>
        </div>
        <div class="newphone__rent_noneimage business"></div>
    </div>

    <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedViewBusiness("Stocks")}>{translateText('player2', 'Склад')}</div>
    {#if isOrder}
        <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedViewBusiness("Orders")}>{translateText('player2', 'Активные заказы')}</div>
    {/if}
    <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedViewBusiness("Stats")}>{translateText('player2', 'Статистика за месяц')}</div>
    {#if isProductList}
        <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedViewBusiness("TopOrders")}>{translateText('player2', 'Рейтинг покупок')}</div>
    {/if}
    <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedViewBusiness("TopClients")}>{translateText('player2', 'Рейтинг покупателей')}</div>
    <div class="newphone__project_button property" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => executeClient ("gps.pointDefault", "biz")}>{translateText('player2', 'Показать на карте')}</div>
    <div class="newphone__project_button" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onSell}>{translateText('player2', 'Продать за')} ${format("money", stats.sellPrice)}</div>
    <div class="violet box-center m-top10" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onSelectedView ()}>{translateText('player2', 'Назад')}</div>
</div>