<script>
    import { onDestroy } from 'svelte';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    import { executeClient, executeClientToGroup } from 'api/rage';
    import { currentPage } from '../../stores';
    import { onInputFocus, onInputBlur } from '../../data';
    import { categoryLabels, statusLabel, carKey } from './data';
    export let cars=[];
    export let capacity=null;
    export let favorites=[];
    export let canFavorite=false;
    export let onSelect;
    export let onFavorite;
    let query='';
    let category='all';
    let failedPhotos={};
    let inputFocused=false;
    const beginInput=()=>{inputFocused=true;onInputFocus();};
    const endInput=()=>{if(inputFocused){inputFocused=false;onInputBlur();}};
    onDestroy(endInput);
    const icons={"all":["M4 4h6v6H4z","M14 4h6v6h-6z","M4 14h6v6H4z","M14 14h6v6h-6z"],"favorites":["M20.8 8.5c0 4.2-8.8 9.6-8.8 9.6S3.2 12.7 3.2 8.5a4.6 4.6 0 0 1 8.8-1.8 4.6 4.6 0 0 1 8.8 1.8Z"],"personal":["M3 12l2.5-5.5h13L21 12v6H3z","M3 12h18M6.5 15h2M15.5 15h2M5 18v2M19 18v2"],"rent":["M3 12l2.5-5.5h8M3 12h11M3 12v6h11M5 18v2M6.5 15h2","M21 13a4.5 4.5 0 1 0 0 .01Z","M17 10v3h2"],"homeowner":["M3 10l9-7 9 7M5 9v12h14V9M8 21v-8h8v8M8 16h8"],"resident":["M16 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z","M4 21v-2a8 8 0 0 1 16 0v2Z"]};
    const categories=['personal','rent','homeowner','resident'];
    $: availableTabs=[{key:'all',name:'Все'},{key:'favorites',name:'Избранное'},...categories.filter(key=>cars.some(car=>car.category===key)).map(key=>({key,name:categoryLabels[key]}))];
    $: if(!availableTabs.some(tab=>tab.key===category))category='all';
    $: rows=cars.map(car=>({car,art:getVehicleArt(car.model),key:carKey(car)}));
    $: visible=rows.filter(({car,art,key})=>(category==='all'||category==='favorites'&&favorites.includes(key)||category===car.category)&&
        [car.model,art.name,art.brandName,car.number,car.header].some(value=>String(value??'').toLocaleLowerCase().includes(query.trim().toLocaleLowerCase())));
    const markFailed = key=>{failedPhotos={...failedPhotos,[key]:true};};
    function rentRoute(){executeClient('gps.name','Ближайшая аренда транспорта');executeClientToGroup('close');}
</script>
<div class="ap-filters" aria-label="Категории транспорта">
    {#each availableTabs as tab (tab.key)}
        <button type="button" aria-label={tab.name} title={tab.name} class:ap-active={category===tab.key} aria-pressed={category===tab.key} onclick={()=>category=tab.key}>
            <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">
                {#each icons[tab.key] as path}<path d={path}/>{/each}
            </svg>
        </button>
    {/each}
</div>
<div class="ap-current-category">{availableTabs.find(tab=>tab.key===category)?.name}</div>
<label class="ap-search"><span aria-hidden="true" class="phoneicons-search"></span><input type="search" aria-label="Поиск транспорта" placeholder="Поиск по номеру или модели" bind:value={query} onfocus={beginInput} onblur={endInput}/></label>
{#if capacity}<div class="ap-capacity"><span>Места в гараже</span><strong>{capacity.garageOccupied} из {capacity.garageCapacity}</strong></div>{/if}
<div class="ap-list" aria-label="Список транспорта">
    {#each visible as {car,art,key} (key)}
        <div class="ap-card">
            <button type="button" class="ap-card-action" aria-label={'Транспорт '+car.number} onclick={event=>onSelect(car,event)}>
                <div class="ap-card-text">
                    <strong>{art.name}</strong>
                    <div class="ap-plate">{car.number}</div>
                    <span class="ap-status" class:ap-busy={car.status==='occupied'||car.status==='impound'||car.status==='pending'}>{statusLabel(car)}</span>
                </div>
                <div class="ap-picture">
                    {#if art.photo&&!failedPhotos[key]}<img class="ap-photo" src={art.photo} alt={art.name} onerror={()=>markFailed(key)}/>{:else}<span>Нет изображения</span>{/if}
                </div>
            </button>
            <button type="button" class="ap-favorite" class:ap-saved={favorites.includes(key)} aria-label={(favorites.includes(key)?'Убрать из избранного: ':'В избранное: ')+car.number} title="Избранное" aria-pressed={favorites.includes(key)} disabled={!canFavorite} onclick={()=>onFavorite(car)}>★</button>
        </div>
    {:else}
        <div class="ap-empty" role="status">
            <strong>{cars.length?'Нет подходящего транспорта':'Транспорта нет'}</strong>
            {#if cars.length}<span>Измените запрос или категорию.</span>{:else}<span>Возьмите транспорт в аренду или вызовите такси.</span><button type="button" class="ap-primary" onclick={rentRoute}>Найти аренду</button><button type="button" class="ap-secondary" onclick={()=>currentPage.set('taxi')}>Вызвать такси</button>{/if}
        </div>
    {/each}
</div>
