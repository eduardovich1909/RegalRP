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
    const icons={all:'▦',favorites:'★',personal:'◆',rent:'◷',homeowner:'⌂',resident:'▤'};
    const categories=['personal','rent','homeowner','resident'];
    $: availableTabs=[{key:'all',name:'Все'},{key:'favorites',name:'Избранное'},...categories.filter(key=>cars.some(car=>car.category===key)).map(key=>({key,name:categoryLabels[key]}))];
    $: if(!availableTabs.some(tab=>tab.key===category))category='all';
    $: rows=cars.map(car=>({car,art:getVehicleArt(car.model),key:carKey(car)}));
    $: visible=rows.filter(({car,art,key})=>(category==='all'||category==='favorites'&&favorites.includes(key)||category===car.category)&&
        [car.model,art.name,art.brandName,car.number,car.header].some(value=>String(value??'').toLocaleLowerCase().includes(query.trim().toLocaleLowerCase())));
    const markFailed = key=>{failedPhotos={...failedPhotos,[key]:true};};
    function rentRoute(){executeClient('gps.name','Ближайшая аренда авто');executeClientToGroup('close');}
</script>
<div class="ap-filters" aria-label="Категории транспорта">
    {#each availableTabs as tab (tab.key)}
        <button type="button" aria-label={tab.name} title={tab.name} class:ap-active={category===tab.key} aria-pressed={category===tab.key} onclick={()=>category=tab.key}>
            <span aria-hidden="true">{icons[tab.key]}</span>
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
