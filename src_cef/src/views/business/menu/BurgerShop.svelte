<script>
    import { executeClient } from 'api/rage';
    import { charMoney } from 'store/chars';
    import { itemsInfo } from 'json/itemsInfo.js';
    import { marketRows } from 'api/market-display.mjs';
    import { onDestroy } from 'svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './css/burger-regal.sass';
    let {elements=[],onExit}=$props();
    let rows=$derived(marketRows(elements,itemsInfo));
    let selectedId=$state(null),failed=$state([]),consumed=$state([]),busy=$state(false);
    let selected=$derived(rows.find(row=>row.id===selectedId)||rows[0]||null);
    let timer;
    $effect(()=>{
        elements;selectedId=null;failed=[];consumed=[];busy=false;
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
    const choose=row=>{selectedId=row.id;};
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
    {:else}
        <svg viewBox="0 0 100 74" aria-hidden="true"><path d="M24 24h52l-5 34H29zM39 24l9-13M61 24l-9-13" fill="none" stroke="currentColor" stroke-width="3" stroke-linejoin="round"/><path d="M42 36v12m16-12v12" stroke="currentColor" stroke-width="3" stroke-linecap="round"/></svg>
    {/if}
{/snippet}
<div id="regal-burger">
    <header>
        <h1>BURGER SHOT</h1>
        <div class="burger-account"><div><span>Баланс</span><strong>{money($charMoney)}</strong></div><button class="burger-exit" type="button" onclick={onExit}><kbd>ESC</kbd>Выйти</button></div>
    </header>
    <h2 class="burger-label">Меню</h2>
    <section class="burger-grid" aria-label="Меню Burger Shot">
        {#each rows as row,i (row.id)}
            <button type="button" class={["burger-tile",selected?.id===row.id?"active":"",i>=3&&rows.length===5?"wide":""]} aria-pressed={selected?.id===row.id} onclick={()=>choose(row)}>
                {#if selected?.id===row.id}<span class="burger-selected" aria-hidden="true">✓</span>{/if}
                <div class="burger-thumb">{@render picture(row)}</div>
                <div class="burger-tile-label"><span>{row.name}</span><strong>{money(row.price)}</strong></div>
            </button>
        {:else}
            <p class="burger-empty">Нет доступных товаров</p>
        {/each}
    </section>
    <aside class="burger-side" aria-label="Выбранный товар">
        {#if selected}
            <h2>{selected.name}</h2>
            <div class="burger-detail-art">{@render picture(selected)}</div>
            {#if selected.description}<p>{selected.description}</p>{/if}
            <div class="burger-bottom">
                {#if consumed.includes(selected.id)}<small>Откройте меню заново для повторной покупки.</small>{/if}
                <div><span>Стоимость</span><strong>{money(selected.price)}</strong></div>
                <button type="button" class="burger-buy" disabled={busy||consumed.includes(selected.id)} onclick={buy}>Купить</button>
            </div>
        {:else}
            <p class="burger-empty">Выберите товар</p>
        {/if}
    </aside>
</div>
