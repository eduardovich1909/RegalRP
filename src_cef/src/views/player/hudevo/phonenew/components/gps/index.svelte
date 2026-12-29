<script>
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import MapPreview from './map-preview.svelte';
    import { currentPage } from '../../stores';
    import { charData } from 'store/chars';
    import { executeClient, executeClientAsync, executeClientAsyncToGroup, executeClientToGroup } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import { onInputFocus, onInputBlur } from '../../data';
    import { onMount,onDestroy,tick } from 'svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './main.sass';

    let catalog=$state({state:'loading',revision:0,position:null,categories:[],rows:[]});
    let selectedKey=$state(''),category=$state('all'),query=$state(''),zoom=$state(0.45),confirmed=$state(false);
    let street=$state(''),area=$state(''),labelLoading=$state(false);
    let generation=0,labelGeneration=0,destroyed=false,timeout,inputFocused=false,previousFocus=null;
    let selected=$derived(catalog.rows.find(row=>row.key===selectedKey)||null);
    let preview=$derived(selected?.pos||catalog.position);
    let rows=$derived(catalog.rows.filter(row=>(category==='all'||category===row.category)&&
        [row.name,row.categoryName,row.description].some(value=>String(value??'').toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()))));
    let shortcuts=$derived([
        ...($charData.houseId?[{key:'house',name:'Дом'}]:[]),
        ...($charData.BizId?[{key:'biz',name:'Бизнес'}]:[]),
        ...($charData.FractionID>0?[{key:'frac',name:'Фракция'}]:[]),
        ...($charData.OrganizationID>0?[{key:'org',name:'Организация'}]:[])
    ]);
    const validPosition=value=>value&&[value.x,value.y,value.z].every(Number.isFinite);
    function fail(){
        catalog={state:'error',revision:0,position:null,categories:[],rows:[]};
        selectedKey='';confirmed=false;street='';area='';labelGeneration++;
    }
    function load(){
        catalog={state:'loading',revision:0,position:null,categories:[],rows:[]};
        selectedKey='';query='';category='all';confirmed=false;street='';area='';labelGeneration++;
        generation++;clearTimeout(timeout);
        timeout=setTimeout(()=>{if(!destroyed&&catalog.state==='loading')fail();},10000);
        executeClientToGroup('gps.refresh');
    }
    async function updateCatalog(){
        const request=++generation;
        try{
            const raw=await executeClientAsyncToGroup('gps.catalog');
            if(destroyed||request!==generation)return;
            const data=JSON.parse(raw);
            if(!data||!['loading','ready','error'].includes(data.state)||!Number.isSafeInteger(data.revision)||!Array.isArray(data.categories)||!Array.isArray(data.rows))throw Error('GPS catalogue');
            if(data.state==='error'){clearTimeout(timeout);fail();return;}
            const categories=data.categories.filter(c=>Number.isSafeInteger(c.id)&&typeof c.name==='string');
            const rows=data.state==='ready'?data.rows.filter(row=>typeof row.key==='string'&&typeof row.name==='string'&&validPosition(row.pos)&&categories.some(c=>c.id===row.category)):[];
            catalog={state:data.state,revision:data.revision,position:validPosition(data.position)?data.position:null,categories,rows};
            if(data.state==='ready')clearTimeout(timeout);
            if(!rows.some(row=>row.key===selectedKey))selectedKey='';
            if(category!=='all'&&!categories.some(c=>c.id===category))category='all';
        }catch{if(!destroyed&&request===generation){clearTimeout(timeout);fail();}}
    }
    async function labels(pos){
        const id=++labelGeneration;
        street='';area='';
        if(!validPosition(pos)){labelLoading=false;return;}
        labelLoading=true;
        const values=await Promise.allSettled([executeClientAsync('getStreetName',pos),executeClientAsync('getAreaName',pos)]);
        if(destroyed||id!==labelGeneration)return;
        street=values[0].status==='fulfilled'&&typeof values[0].value==='string'?values[0].value:'';
        area=values[1].status==='fulfilled'&&typeof values[1].value==='string'?values[1].value:'';
        labelLoading=false;
    }
    $effect(()=>{labels(preview);});
    addListernEvent('phoneGpsLoad',updateCatalog);
    onMount(load);
    onDestroy(()=>{destroyed=true;generation++;labelGeneration++;clearTimeout(timeout);if(inputFocused){inputFocused=false;onInputBlur();}});
    function focusInput(){inputFocused=true;onInputFocus();}
    function blurInput(){if(inputFocused){inputFocused=false;onInputBlur();}}
    async function select(row,event){
        previousFocus=event?.currentTarget;selectedKey=row.key;confirmed=false;await tick();
        document.querySelector('#regal-phone-gps .gps-back')?.focus();
    }
    async function back(){
        if(selectedKey){selectedKey='';confirmed=false;await tick();if(previousFocus?.isConnected)previousFocus.focus({preventScroll:true});}
        else currentPage.set('mainmenu');
    }
    async function route(){
        if(!selected||confirmed||catalog.state!=='ready')return;
        confirmed=true;
        const key=selected.key,revision=catalog.revision;
        try{
            const result=JSON.parse(await executeClientAsyncToGroup('gps.setRoute',{revision,key}));
            if(destroyed||key!==selectedKey||revision!==catalog.revision)return;
            if(result?.ok){executeClientToGroup('close');return;}
        }catch{}
        confirmed=false;load();
    }
    function defaultPoint(key){
        if(!shortcuts.some(item=>item.key===key))return;
        executeClient('gps.pointDefault',key);executeClientToGroup('close');
    }
    const distanceText=value=>Number.isFinite(value)?(value>=1000?(value/1000).toFixed(1)+' км':Math.max(0,Math.round(value))+' м')+' по прямой':'Расстояние недоступно';
</script>
<div id="regal-phone-gps" class="newphone__rent">
    <Header/>
    <div class="gps-content">
        <div class="gps-heading"><button class="gps-back" type="button" aria-label="Назад" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={back}>‹</button><div class="gps-heading-text"><span>REGAL / GPS</span><h2>Навигатор</h2></div><button class="gps-refresh" type="button" aria-label="Обновить точки" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={load}>↻</button></div>
        <div class="gps-map-card">
            <MapPreview position={preview} currentPosition={catalog.position} selected={!!selected} {zoom}/>
            {#if preview}
                <div class="gps-map-zoom">
                    <button type="button" aria-label="Приблизить карту" disabled={zoom>=0.8} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>zoom=Math.min(0.8,zoom+0.15)}>+</button>
                    <button type="button" aria-label="Отдалить карту" disabled={zoom<=0.3} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>zoom=Math.max(0.3,zoom-0.15)}>−</button>
                </div>
            {/if}
        </div>
        <div class="gps-location">
            <span>{selected?'Точка назначения':'Ваше местоположение'}</span>
            <strong>{street||(labelLoading?'Уточняем адрес…':preview?'Адрес не определён':'Геопозиция недоступна')}</strong>
            {#if area}<small>{area}</small>{/if}
        </div>
        {#if catalog.state==='loading'}
            <div class="gps-empty" role="status">Загрузка навигатора…</div>
        {:else if catalog.state==='error'}
            <div class="gps-empty" role="status"><strong>Не удалось загрузить навигатор</strong><button class="gps-route" type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={load}>Повторить</button></div>
        {:else if selected}
            <div class="gps-detail">
                <span class="gps-detail-category">{selected.categoryName}</span>
                <h3>{selected.name}</h3>
                <p>{distanceText(selected.dist)}</p>
                {#if selected.description}<p class="gps-description">{selected.description}</p>{/if}
                <button class="gps-route" type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={route} disabled={confirmed}>{confirmed?'Передаём точку…':'Построить маршрут'}</button>
                <p class="gps-description">Точка будет передана в штатный GPS. Маршрут рассчитает игра.</p>
            </div>
        {:else}
            {#if shortcuts.length}
                <div class="gps-shortcuts" aria-label="Ваши места">
                    {#each shortcuts as item (item.key)}<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>defaultPoint(item.key)}>{item.name}</button>{/each}
                </div>
            {/if}
            <label class="gps-search">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 5 5"/></svg>
                <input type="search" aria-label="Поиск места" placeholder="Поиск места" bind:value={query} onfocus={focusInput} onblur={blurInput}/>
            </label>
            <nav class="gps-categories" aria-label="Категории мест">
                <button type="button" class={category==='all'?'active':''} aria-pressed={category==='all'} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>category='all'}>Все</button>
                {#each catalog.categories as cat (cat.id)}
                    <button type="button" class={category===cat.id?'active':''} aria-pressed={category===cat.id} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>category=cat.id}>{cat.name}</button>
                {/each}
            </nav>
            <div class="gps-list" aria-label="Список мест">
                {#each rows as row (row.key)}
                    <button class="gps-row" type="button" aria-label={'Место '+row.name} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={event=>select(row,event)}>
                        <span class="gps-row-pin" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 22s7-6 7-13a7 7 0 1 0-14 0c0 7 7 13 7 13Z"/><circle cx="12" cy="9" r="2"/></svg></span>
                        <span class="gps-row-text"><strong>{row.name}</strong><small>{row.categoryName} · {distanceText(row.dist)}</small></span><span class="gps-chevron" aria-hidden="true">›</span>
                    </button>
                {:else}
                    <div class="gps-empty" role="status"><strong>{catalog.rows.length?'Нет подходящих мест':'Нет доступных точек'}</strong><span>Измените запрос или обновите список.</span></div>
                {/each}
            </div>
        {/if}
    </div>
    <HomeButton/>
</div>
