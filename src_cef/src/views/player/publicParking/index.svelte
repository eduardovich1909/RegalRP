<script>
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
    <div class="parking-panel" role="dialog" aria-modal="true" aria-label="Автосервис парковки">
        <header class="parking-header">
            <div>
                <span class="parking-brand">REGAL / AUTO PLUS</span>
                <h1>Автосервис парковки</h1>
                <p>{data?.site||'Парковка'}</p>
            </div>
            <button type="button" class="parking-close" onclick={close} aria-label="Закрыть парковку">Закрыть <kbd>ESC</kbd></button>
        </header>
        {#if data}
            <div class="parking-overview">
                <div class="parking-slot"><span>Свободные места для доставки</span><strong>{data.free} <small>из {data.total}</small></strong></div>
                <div class="parking-slot"><span>Личный транспорт</span><strong>{data.rows.length}</strong></div>
                {#if data.safe}<div class="parking-zone"><span class="parking-dot"></span> Зелёная зона</div>{/if}
            </div>
            <div class="parking-content">
                <div class="parking-catalogue">
                    <div class="parking-tools">
                        <nav aria-label="Категории транспорта">
                            {#each [{id:'all',name:'Все'},{id:'available',name:'Доступные'},{id:'favorites',name:'Избранное'}] as item}
                                <button type="button" class={tab===item.id?"active":""} aria-pressed={tab===item.id} onclick={()=>tab=item.id}>{item.name}</button>
                            {/each}
                        </nav>
                        <label class="parking-search"><span aria-hidden="true">⌕</span><input type="search" aria-label="Поиск транспорта" placeholder="Поиск по номеру или модели" bind:value={query}/></label>
                    </div>
                    <div class="parking-grid" aria-label="Список транспорта">
                        {#each rows as {row,art} (row.id)}
                            <article class={["parking-card",selectedId===row.id&&"selected-card"]}>
                                <button type="button" class="parking-card-select" aria-label={'Транспорт '+row.number} aria-pressed={selectedId===row.id} onclick={()=>select(row)}>
                                    <div class="parking-card-top">
                                        <div><h2>{art.name}</h2><span class="parking-plate">{row.number}</span></div>
                                        {#if art.logo&&!failedLogos[row.id]}<img class="parking-logo" src={art.logo} alt={art.brandName??''} onerror={()=>failedLogos={...failedLogos,[row.id]:true}}/>{/if}
                                    </div>
                                    <div class="parking-photo">{#if art.photo&&!failedPhotos[row.id]}<img src={art.photo} alt={art.name} onerror={()=>failedPhotos={...failedPhotos,[row.id]:true}}/>{:else}<span>Нет изображения</span>{/if}</div>
                                    <span class={["parking-status",row.canDeliver&&"ready"]}>{status(row,data.free)}</span>
                                </button>
                                <button type="button" class={["parking-favorite",favorites.includes(key(row))&&"saved"]} aria-label={(favorites.includes(key(row))?'Убрать из избранного: ':'В избранное: ')+row.number} title="Избранное" aria-pressed={favorites.includes(key(row))} disabled={!scope} onclick={()=>favorite(row)}>★</button>
                            </article>
                        {:else}
                            <div class="parking-empty"><strong>{data.rows.length?'Нет подходящего транспорта':'Транспорта нет'}</strong><span>Измените запрос или вернитесь к списку.</span></div>
                        {/each}
                    </div>
                </div>
                <aside class="parking-detail" aria-label="Выбранный транспорт">
                    {#if selected}
                        <span class="parking-brand">ЛИЧНЫЙ ТРАНСПОРТ</span>
                        <h2>{art.name}</h2><p class="parking-plate">{selected.number}</p>
                        <div class="parking-detail-photo">{#if art.photo&&!failedPhotos[selected.id]}<img src={art.photo} alt={art.name} onerror={()=>failedPhotos={...failedPhotos,[selected.id]:true}}/>{:else}<span>Нет изображения</span>{/if}</div>
                        <div class="parking-line"><span>Статус</span><strong>{status(selected,data.free)}</strong></div>
                        {#if selected.price}<div class="parking-line"><span>Стоимость доставки</span><strong>${format('money',selected.price)}</strong></div>{/if}
                        <button class="parking-deliver" type="button" onclick={deliver} disabled={!selected.canDeliver||confirmed}>{confirmed?'Запрос обрабатывается…':selected.route?'Построить маршрут':'Доставить на парковку'}</button>
                        <p class="parking-note">Доставка с восстановлением на свободное место рядом с автосервисом. Текущая стоимость берётся из настроек сервера. Оплата наличными после проверки.</p>
                    {:else}
                        <div class="parking-empty parking-empty-detail"><strong>Выберите транспорт</strong><span>В списке отображается личный транспорт. Сервер проверит состояние машины и свободное место перед оплатой.</span></div>
                    {/if}
                </aside>
            </div>
        {:else}<div class="parking-empty"><strong>Парковка недоступна</strong></div>{/if}
        <footer class="parking-footer">Автосервис доставляет только доступный личный транспорт. Арендованные и организационные машины не поддерживаются.</footer>
    </div>
</div>
