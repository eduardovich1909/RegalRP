<script>
    import VehicleTitle from "components/VehicleTitle.svelte";
    import './assets/css/main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import { untrack } from 'svelte';
    import { charMoney } from 'store/chars';
    import { executeClient } from 'api/rage';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    let { viewData } = $props();

    const validQuote = n => Number.isInteger(n) && n >= 0 && n <= 2147483647;
    const parseVehicles = data => {
        try {
            const items=typeof data==='string'?JSON.parse(data):data;
            if(!Array.isArray(items))return [];
            const counts=new Map();
            for(const item of items)if(item&&validQuote(item.Id))counts.set(item.Id,(counts.get(item.Id)||0)+1);
            return items.filter(item=>item&&typeof item.Model==='string'&&validQuote(item.Id)&&counts.get(item.Id)===1&&typeof item.IsJob==='boolean'&&Array.isArray(item.Prices)&&item.Prices.length===(item.IsJob?1:8)&&item.Prices.every(validQuote));
        }catch{return [];}
    };
    let vehicles=$derived(parseVehicles(viewData));
    let rentalRows=$derived(vehicles.map(item=>({item,art:getVehicleArt(item.Model)})));
    let selectedId=$state(null),hours=$state(1),colorId=$state(0),grid=$state();
    let failedPhotos=$state({}),failedLogos=$state({});
    let selected=$derived(vehicles.find(item=>item.Id===selectedId)||vehicles[0]||null);
    let selectedArt=$derived(selected?getVehicleArt(selected.Model):null);
    const colors=['#000','#fff','#e60000','#ff7300','#f0f000','#00e600','#00cdff','#0000e6','#be3ca5'];
    const hourWord=n=>n===1?'час':n>=2&&n<=4?'часа':'часов';
    const dollars=n=>validQuote(n)?'$ '+String(n).replace(/\B(?=(\d{3})+(?!\d))/g,' '):'—';
    const speed=n=>Number.isSafeInteger(n)&&n>0&&n<=10000?n+' км/ч':'—';
    let total=$derived(selected?selected.Prices[(selected.IsJob?1:hours)-1]:null);
    $effect(()=>{
        viewData;
        untrack(()=>{
            selectedId=null;hours=1;colorId=0;failedPhotos={};failedLogos={};
            if(grid)grid.scrollTop=0;
        });
    });
    function choose(item){
        if(!vehicles.includes(item))return;
        selectedId=item.Id;hours=1;colorId=0;
    }
    function onBuy(){
        if(!selected)return;
        const duration=selected.IsJob?1:Number(hours);
        if(!Number.isInteger(duration)||duration<1||duration>8)return;
        const quotedPrice=selected.Prices[duration-1];
        if(!validQuote(quotedPrice))return;
        if(!validQuote($charMoney)||$charMoney<quotedPrice){window.notificationAdd(1,9,'У Вас не достаточно средств!',3000);return;}
        executeClient('client.rentcar.buy', selected.Id, colorId, duration, quotedPrice);
    }
    const onExit=()=>executeClient('client.rentcar.exit');
    const onKey=event=>{if(event.key==='Escape'&&!event.repeat){event.preventDefault();onExit();}};
</script>
<svelte:window onkeydown={onKey}/>
{#snippet photo(art)}
    {#if art.photo&&!failedPhotos[art.photo]}
        <img class="rent-photo" src={art.photo} alt={art.name} onerror={()=>failedPhotos[art.photo]=true}/>
    {:else}
        <span class="rent-empty-photo">Изображение отсутствует</span>
    {/if}
{/snippet}
{#snippet logo(art)}
    {#if art.logo&&!failedLogos[art.logo]}
        <img class="rent-brand-logo" src={art.logo} alt={art.brandName||''} onerror={()=>failedLogos[art.logo]=true}/>
    {/if}
{/snippet}
<div id="arenda-page">
    <header class="rent-header">
        <h1>Аренда транспорта</h1>
        <div class="rent-account"><div><span>Баланс</span><strong>{dollars($charMoney)}</strong></div><button class="rent-close" type="button" onclick={onExit}><kbd>ESC</kbd>Выйти</button></div>
    </header>
    <h2 class="rent-label">Доступный транспорт</h2>
    <section class="rent-panel" aria-label="Доступный транспорт">
        <div class="rent-grid" bind:this={grid}>
            {#each rentalRows as {item,art} (item.Id)}
                <article class="rent-card">
                    <button class={['rent-card__button',selected?.Id===item.Id?'active':'']} type="button" aria-pressed={selected?.Id===item.Id} aria-label={art.name} onclick={()=>choose(item)}>
                        <div class="rent-card__header"><h2><VehicleTitle name={art.name} isRL={art.isRL}/></h2>{@render logo(art)}</div>
                        <div class="rent-card__image">{@render photo(art)}</div>
                        <div class="rent-card__footer"><div class="rent-price">{dollars(item.Prices[0])}<span> / час</span></div><span class="rent-card-speed">{speed(item.MaxSpeedKmh)}</span></div>
                    </button>
                </article>
            {:else}
                <p class="rent-empty">Нет доступного транспорта</p>
            {/each}
        </div>
    </section>
    <aside class="rent-detail" aria-label="Оформление аренды">
        {#if selected&&selectedArt}
            <div class="rent-detail__identity"><div><h2><VehicleTitle name={selectedArt.name} isRL={selectedArt.isRL}/></h2><p>Макс. скорость <strong>{speed(selected.MaxSpeedKmh)}</strong></p></div>{@render logo(selectedArt)}</div>
            <div class="rent-detail__image">{@render photo(selectedArt)}</div>
            {#if !selected.IsJob}
                <section class="rent-duration">
                    <div class="rent-detail__label"><label for="rent-hours">Срок аренды</label><strong>{hours} {hourWord(hours)}</strong></div>
                    <input type="range" id="rent-hours" min="1" max="8" step="1" bind:value={hours} aria-label="Срок аренды" style={'--range-progress:'+((hours-1)/7*100)+'%'}/>
                    <div class="rent-range-labels"><span>1 час</span><span>8 часов</span></div>
                </section>
            {:else}
                <div class="rent-detail__label rent-job-duration"><span>Срок аренды</span><strong>1 час</strong></div>
            {/if}
            <section class="rent-color" aria-label="Цвет транспорта">
                <div class="rent-detail__label">Цвет</div>
                <div class="rent-color__list">
                    {#each colors as value,index}
                        <button type="button" class={['rent-color__button',colorId===index?'active':'']} aria-label={'Цвет '+(index+1)} aria-pressed={colorId===index} style:background={value} onclick={()=>colorId=index}></button>
                    {/each}
                </div>
            </section>
            <div class="rent-bottom"><div><span>Стоимость</span><strong class="rent-total">{dollars(total)}</strong></div><button type="button" class="rent-buy" aria-label="Арендовать сейчас" onclick={onBuy}>Арендовать</button></div>
        {:else}
            <p class="rent-empty">Выберите транспорт</p>
        {/if}
    </aside>
</div>
