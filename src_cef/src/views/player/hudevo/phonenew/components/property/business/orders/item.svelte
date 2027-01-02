<script>
    import { translateText } from 'lang'
    import { format } from 'api/formatter'
    import {propertyBridge} from "api/property-rage";
    const {executeClientAsyncToGroup, executeClientToGroup}=propertyBridge();
    import {addListernEvent} from "api/functions";
    import {onDestroy} from "svelte";
    import { getPng } from './../data'

    export let selectedOrderName;
    export let onSelectedOrderName;
    export let onSelectedViewOrder;

    let order = null, failed = false, pending = false, generation = 0, destroyed = false;

    const updateData = async () => {
        const seq = ++generation, name = selectedOrderName;
        pending = true;
        failed = false;
        try {
            const value = JSON.parse(await executeClientAsyncToGroup("business.getOrder", name));
            if (destroyed || seq !== generation || name !== selectedOrderName) return;
            if (!value || value.name !== name || !Number.isSafeInteger(value.uid) || value.uid <= 0 ||
                !Number.isSafeInteger(value.count) || value.count <= 0 || !Number.isFinite(value.price) || value.price < 0)
                throw Error("Invalid order");
            order = value;
        } catch {
            if (!destroyed && seq === generation) { order = null; failed = true; }
        } finally {
            if (!destroyed && seq === generation) pending = false;
        }
    }
    updateData ();
    addListernEvent ("phoneBusinessUpdate", updateData);
    onDestroy(() => {destroyed = true; generation++;});

    const onSelectBack = () => {
        onSelectedViewOrder ("List");
        onSelectedOrderName ("");
    }

    const cancelOrder = () => {
        if (pending || !order || order.name !== selectedOrderName || !window.loaderData.delay ("business.cancelOrder", 1.5))
            return;

        executeClientToGroup("business.cancelOrder", order.uid);
        onSelectBack ();
    }
    import { fade } from 'svelte/transition'
</script>
<div class="newphone__rent_list" in:fade>
    {#if order}
    <div class="newphone__rent_none hover">
        <div class="box-column">
            <div class="box-flex">
                <div class="violet">{order.name}</div>
            </div>
            <div class="gray">{translateText('player2', 'Количество')}: <span class="violet">{order.count}</span></div>
            <div class="gray mt-5">{translateText('player2', 'Потрачено')}: <span class="green">${format("money", order.price)}</span></div>
        </div>
        <div class="newphone__rent_noneimage person" style="background-image: url({getPng(order.productType, order.name, order.itemId)})"></div>
    </div>
    {#if !pending}<div class="newphone__project_button" on:click={cancelOrder}>{translateText('player2', 'Отменить')}</div>{/if}
    {:else if failed}<div class="rp-empty" role="status">Не удалось загрузить заказ</div>{/if}
    <div class="violet box-center m-top10" on:click={onSelectBack}>{translateText('player2', 'Назад')}</div>
</div>