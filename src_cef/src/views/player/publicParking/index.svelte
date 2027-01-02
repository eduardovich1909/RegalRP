<script>
    import VehicleTitle from "components/VehicleTitle.svelte";
    import './main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import { executeClient } from 'api/rage';
    import { format } from 'api/formatter';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    import { loadFavorites, saveFavorites } from '../hudevo/phonenew/components/cars/data';
    import { charUUID, charMoney } from 'store/chars';
    import { untrack } from 'svelte';

    let { viewData } = $props();
    let data=$derived(viewData && typeof viewData.menu==='string' && Array.isArray(viewData.rows)?viewData:null);
    let query=$state(''),tab=$state('all'),favorites=$state([]),selectedId=$state(null),confirmed=$state(false),failedPhotos=$state({}),failedLogos=$state({});
    let selected=$derived(data?.rows.find(row=>row.id===selectedId)||null);
    let art=$derived(selected?getVehicleArt(selected.model):null);
    let scope=$derived(data?.scope===$charUUID?data.scope:null);
    const key=row=>`car:${row.id}`;
    const statusLabels={available:'Готов к доставке',stored:'На хранении',road:'На карте',occupied:'Транспорт занят',impound:'На штрафстоянке',pending:'Проверяется',unavailable:'Доставка недоступна'};
    function status(row,free){return (row.status==='available'||row.status==='stored')&&free===0?'Нет свободных мест':row.status==='unavailable'&&row.reason?row.reason:statusLabels[row.status]||statusLabels.unavailable;}
    let rows=$derived((data?.rows||[]).map(row=>({row,art:getVehicleArt(row.model)})).filter(({row,art})=>
        (tab==='all'||tab==='favorites'&&favorites.includes(key(row))||tab==='available'&&row.canDeliver)&&
        [row.model,row.number,art.name,art.brandName].some(i=>String(i??'').toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()))));
    $effect(()=>{
        const current=data?.menu;
        const owner=scope;
        untrack(()=>{query='';tab='all';selectedId=null;confirmed=false;failedPhotos={};failedLogos={};favorites=loadFavorites(owner);});
    });
    function favorite(row){
        if(!scope)return;
        const value=key(row);favorites=favorites.includes(value)?favorites.filter(x=>x!==value):[...favorites,value].slice(-200);
        saveFavorites(scope,favorites);
    }
    function select(row){if(!confirmed)selectedId=row.id;}
    function close(){if(data)executeClient('client.publicParking.exit',data.menu);}
    function deliver(){
        if(!data||!selected?.canDeliver||confirmed||(!selected.route&&(!Number.isSafeInteger(selected.price)||selected.price<=0)))return;
        if(!selected.route&&$charMoney<selected.price){window.notificationAdd(1,9,'Недостаточно наличных',3000);return;}
        confirmed=true;executeClient('client.publicParking.deliver',data.menu,selected.id);
    }
    function keyboard(event){if(event.key!=='Escape'||event.repeat)return;event.preventDefault();if(!confirmed){if(selectedId!==null)selectedId=null;else close();}}
</script>
<svelte:window onkeydown={keyboard}/>
<div id="regal-public-parking">
    <div class={["parking-panel",selected?"has-selection":""]} role="dialog" aria-modal="true" aria-label="Парковка">
        <header class="parking-header">
            <h1>Парковка</h1>
            <div class="parking-account"><div><span>Баланс</span><strong>{Number.isSafeInteger($charMoney)&&$charMoney>=0?'$ '+format('money',$charMoney):'—'}</strong></div><button type="button" class="parking-close" onclick={close} aria-label="Закрыть парковку"><kbd>ESC</kbd>Выйти</button></div>
        </header>
        {#if data}
            <div class="parking-content">
                <div class="parking-catalogue">
                    <div class="parking-tools">
                        <nav aria-label="Категории транспорта">
                            {#each [{id:'all',name:'Все'},{id:'available',name:'Доступные'},{id:'favorites',name:'Избранное'}] as item}
                                <button type="button" class={tab===item.id?"active":""} aria-pressed={tab===item.id} onclick={()=>tab=item.id}>{item.name}</button>
                            {/each}
                        </nav>
                        <label class="parking-search"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="6" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="m15 15 6 6" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/></svg><input type="search" aria-label="Поиск транспорта" placeholder="Поиск по номеру или модели" bind:value={query}/></label>
                    </div>
                    <div class="parking-grid" aria-label="Список транспорта">
                        {#each rows as {row,art} (row.id)}
                            <article class={["parking-card",selectedId===row.id&&"selected-card"]}>
                                <button type="button" class="parking-card-select" aria-label={'Транспорт '+row.number} aria-pressed={selectedId===row.id} onclick={()=>select(row)}>
                                    <div class="parking-card-top">
                                        <div><h2><VehicleTitle name={art.name} isRL={art.isRL}/></h2><span class="parking-plate">{row.number}</span></div>
                                        {#if art.logo&&!failedLogos[row.id]}<img class="parking-logo" src={art.logo} alt={art.brandName??''} onerror={()=>failedLogos={...failedLogos,[row.id]:true}}/>{/if}
                                    </div>
                                    <div class="parking-photo">{#if art.photo&&!failedPhotos[row.id]}<img src={art.photo} alt={art.name} onerror={()=>failedPhotos={...failedPhotos,[row.id]:true}}/>{:else}<span>Нет изображения</span>{/if}</div>
                                    <span class={["parking-status",row.canDeliver&&!row.route&&"ready",row.route&&"route"]}>{status(row,data.free)}</span>
                                </button>
                                <button type="button" class={["parking-favorite",favorites.includes(key(row))&&"saved"]} aria-label={(favorites.includes(key(row))?'Убрать из избранного: ':'В избранное: ')+row.number} title="Избранное" aria-pressed={favorites.includes(key(row))} disabled={!scope} onclick={()=>favorite(row)}>{favorites.includes(key(row))?'★':'☆'}</button>
                            </article>
                        {:else}
                            <div class="parking-empty"><strong>{data.rows.length?'Нет подходящего транспорта':'Транспорта нет'}</strong></div>
                        {/each}
                    </div>
                </div>
                {#if selected}
                    <aside class="parking-detail" aria-label="Выбранный транспорт">
                        <div class="parking-detail-top"><div><h2><VehicleTitle name={art.name} isRL={art.isRL}/></h2><span class="parking-plate">{selected.number}</span></div>
                            {#if art.logo&&!failedLogos[selected.id]}<img class="parking-logo" src={art.logo} alt={art.brandName??''} onerror={()=>failedLogos={...failedLogos,[selected.id]:true}}/>{/if}
                        </div>
                        <div class="parking-detail-photo">{#if art.photo&&!failedPhotos[selected.id]}<img src={art.photo} alt={art.name} onerror={()=>failedPhotos={...failedPhotos,[selected.id]:true}}/>{:else}<span>Нет изображения</span>{/if}</div>
                        <div class="parking-detail-data">
                            <div class="parking-line"><span>Статус</span><strong class={selected.canDeliver&&!selected.route?'ready':''}>{status(selected,data.free)}</strong></div>
                            <div class="parking-line"><span>Свободные места</span><strong>{data.free} / {data.total}</strong></div>
                        </div>
                        <div class="parking-bottom">
                            {#if !selected.route&&selected.price}<div class="parking-line parking-cost"><span>Стоимость доставки</span><strong>$ {format('money',selected.price)}</strong></div>{/if}
                            <button class="parking-deliver" type="button" onclick={deliver} disabled={!selected.canDeliver||confirmed}>{confirmed?'Запрос обрабатывается…':selected.route?'Построить маршрут':'Доставить на парковку'}</button>
                        </div>
                    </aside>
                {/if}
            </div>
        {:else}<div class="parking-empty"><strong>Парковка недоступна</strong></div>{/if}
    </div>
</div>
