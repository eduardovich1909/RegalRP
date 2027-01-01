<script>
    import { executeClient } from 'api/rage';
    import { charMoney } from 'store/chars';
    import { itemsInfo } from 'json/itemsInfo.js';
    import { marketRows,filterMarketRows } from 'api/market-display.mjs';
    import { onDestroy } from 'svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './css/market-regal.sass';
    let {elements=[],onExit}=$props();
    let rows=$derived(marketRows(elements,itemsInfo));
    const groups=[['all','Все'],['food','Еда и напитки'],['tools','Инструменты'],['accessories','Аксессуары']];
    let available=$derived(groups.filter(([key])=>key==='all'||rows.some(row=>row.category===key)));
    let category=$state('all'),query=$state(''),selectedId=$state(null),consumed=$state([]),failed=$state([]),busy=$state(false);
    let list=$derived(filterMarketRows(rows,category,query));
    let selected=$derived(list.find(row=>row.id===selectedId)||list[0]||null);
    let timer;
    $effect(()=>{
        // A fresh server menu refreshes the exact currently offered rows.
        elements;category='all';query='';selectedId=null;consumed=[];failed=[];busy=false;
        if(timer)clearTimeout(timer);
    });
    onDestroy(()=>{if(timer)clearTimeout(timer);});
    const money=n=>Number.isSafeInteger(n)&&n>=0?'$ '+String(n).replace(/\B(?=(\d{3})+(?!\d))/g,' '):'—';
    const art=row=>{
        if(row.artId===null||failed.includes(row.artId))return null;
        const path='inventoryItems/items/'+row.artId+'.png';
        return window.regalAssets?.has(path)?'cloud/'+path:null;
    };
    const imageError=row=>{failed=[...failed,row.artId];};
    const select=row=>{selectedId=row.id;};
    const setCategory=key=>{category=key;selectedId=null;};
    const buy=()=>{
        if(!selected||busy||consumed.includes(selected.id))return;
        const row=selected;busy=true;
        if(row.singleUse)consumed=[...consumed,row.id];
        executeClient('client.sm.marketBuy',row.id);
        timer=setTimeout(()=>busy=false,550);
    };
</script>
{#snippet picture(row)}
    {#if art(row)}
        <img src={art(row)} alt={row.name} onerror={()=>imageError(row)}/>
    {:else if row.singleUse&&row.artId===null}
        <svg viewBox="0 0 100 74" aria-hidden="true"><rect x="7" y="13" width="86" height="48" rx="6" fill="none" stroke="currentColor" stroke-width="3"/><path d="M66 14v46" stroke="currentColor" stroke-dasharray="4 5" stroke-width="2"/><path d="M26 26h25M26 36h17M26 46h24" stroke="currentColor" stroke-width="3" stroke-linecap="round"/></svg>
    {:else}
        <svg viewBox="0 0 100 74" aria-hidden="true"><path d="M24 24h52l-5 34H29zM39 24l9-13M61 24l-9-13" fill="none" stroke="currentColor" stroke-width="3" stroke-linejoin="round"/><path d="M42 36v12m16-12v12" stroke="currentColor" stroke-width="3" stroke-linecap="round"/></svg>
    {/if}
{/snippet}
<div id="regal-market">
    <header>
        <div class="market-heading"><h1>24/7</h1><span>Магазин</span></div>
        <div class="market-account"><div><span>Баланс</span><strong>{money($charMoney)}</strong></div><button class="market-exit" type="button" onclick={onExit}><kbd>ESC</kbd>Выйти</button></div>
    </header>
    <div class="market-toolbar">
        <nav aria-label="Категории">
            {#each available as [key,title] (key)}
                <button type="button" class={category===key?'active':''} aria-pressed={category===key} onclick={()=>setCategory(key)}>{title}</button>
            {/each}
        </nav>
        <label class="market-search"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="6" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="m15 15 6 6" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/></svg><input aria-label="Поиск товара" placeholder="Поиск" bind:value={query}/></label>
    </div>
    <section class="market-grid" aria-label="Товары">
        {#each list as row (row.id)}
            <button type="button" class={["market-tile",selected?.id===row.id?"active":""]} aria-pressed={selected?.id===row.id} onclick={()=>select(row)}>
                <div class="market-thumb">{@render picture(row)}</div>
                <span>{row.name}</span><strong>{money(row.price)}</strong>
            </button>
        {:else}
            <p class="market-empty">{query?'Ничего не найдено':'Нет доступных товаров'}</p>
        {/each}
    </section>
    <aside class="market-side" aria-label="Выбранный товар">
        {#if selected}
            <h2>{selected.name}</h2>
            <div class="market-detail-art">{@render picture(selected)}</div>
            {#if selected.description}<p>{selected.description}</p>{/if}
            <div class="market-bottom">
                {#if consumed.includes(selected.id)}<small>Для повторной покупки откройте магазин заново.</small>{/if}
                <div><span>Стоимость</span><strong>{money(selected.price)}</strong></div>
                <button type="button" class="market-buy" disabled={busy||consumed.includes(selected.id)} onclick={buy}>Купить</button>
            </div>
        {:else}
            <p class="market-empty">Выберите товар</p>
        {/if}
    </aside>
</div>
