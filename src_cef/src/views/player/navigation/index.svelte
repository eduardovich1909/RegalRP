<script>
    import MapPreview from '../hudevo/phonenew/components/gps/map-preview.svelte';
    import { executeClient, executeClientAsync } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import { onMount, onDestroy, tick, untrack } from 'svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './navigation.css';

    let {session,initialCatalog}=$props();
    let catalog=$state(untrack(()=>normalize(initialCatalog))||{state:'error',revision:0,position:null,categories:[],rows:[]});
    let category=$state(null), query=$state(''), selectedKey=$state(''), confirmed=$state(false);
    let generation=0, destroyed=false, timeout, focused=false, closing=false;
    let previousFocus=null;
    let selected=$derived(catalog.rows.find(r=>r.key===selectedKey)||null);
    let currentCategory=$derived(catalog.categories.find(c=>c.id===category)||null);
    let normalized=$derived(query.trim().toLocaleLowerCase());
    let rows=$derived(catalog.rows.filter(r=>(category===null||r.category===category)&&
      [r.name,r.categoryName,r.description].some(v=>String(v??'').toLocaleLowerCase().includes(normalized))));
    let heading=$derived(selected?.name||currentCategory?.name||'Навигатор');
    function validPosition(p){return p&&[p.x,p.y,p.z].every(Number.isFinite);}
    const distanceText=n=>Number.isFinite(n)?(n>=1000?(n/1000).toFixed(1)+' км':Math.max(0,Math.round(n))+' м')+' по прямой':'Расстояние недоступно';
    const paths={
      'Важное':'<path d="m12 2 3 6 7 1-5 5 1 7-6-3-6 3 1-7-5-5 7-1z"/>',
      'Гос. структуры':'<path d="M3 9 12 3l9 6H3Zm2 11h14M7 10v8m5-8v8m5-8v8M3 21h18"/>',
      'Бизнесы':'<path d="M3 8h18v13H3zm0 0 2-5h14l2 5M8 21v-7h8v7"/>',
      'Работы':'<rect x="3" y="7" width="18" height="14" rx="2"/><path d="M8 7V4h8v3M3 13h18M10 13v3h4v-3"/>',
      'Подработка':'<rect x="3" y="7" width="18" height="14" rx="2"/><path d="M8 7V4h8v3M3 13h18M10 13v3h4v-3"/>',
      'Аренда транспорта':'<path d="m4 13 3-6h10l3 6v6H4zM4 13h16M6 19v2m12-2v2M7 16h2m6 0h2"/>',
      'Автосервис парковки':'<rect x="3" y="3" width="18" height="18" rx="3"/><path d="M9 17V7h5a3 3 0 0 1 0 6H9"/>',
      'Прочее':'<circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/>'
    };
    const pin='<path d="M12 22S5 15 5 9.5a7 7 0 1 1 14 0C19 15 12 22 12 22Z"/><circle cx="12" cy="9.5" r="2.6"/>';
    const categoryIcon=name=>Object.prototype.hasOwnProperty.call(paths,name)?paths[name]:pin;
    function fail(){
        catalog={state:'error',revision:0,position:null,categories:[],rows:[]};
        category=null;selectedKey='';confirmed=false;
    }
    function load(){
        clearTimeout(timeout);generation++;
        category=null;selectedKey='';confirmed=false;query='';
        timeout=setTimeout(()=>{if(!destroyed)fail();},10000);
        executeClient('client.phone.gps.refresh');
    }
    function normalize(data){
        if(!data||!['ready','error'].includes(data.state)||!Number.isSafeInteger(data.revision)||!Array.isArray(data.categories)||!Array.isArray(data.rows))return null;
        const categories=data.categories.filter(c=>Number.isSafeInteger(c.id)&&typeof c.name==='string');
        const rows=data.state==='ready'?data.rows.filter(r=>typeof r.key==='string'&&typeof r.name==='string'&&validPosition(r.pos)&&categories.some(c=>c.id===r.category)):[];
        return {state:data.state,revision:data.revision,position:validPosition(data.position)?data.position:null,categories,rows};
    }
    async function updateCatalog(){
        const request=++generation;
        try{
            const raw=await executeClientAsync('phone.gps.catalog');
            if(destroyed||request!==generation)return;
            const data=JSON.parse(raw);
            if(data?.state==='loading')return; // preserve last render until authoritative reply
            const next=normalize(data);if(!next)throw Error('GPS catalogue');
            clearTimeout(timeout);
            if(next.state==='error'){fail();return;}
            // Opaque keys are only valid within their catalogue revision:
            // a removed/reordered category cannot silently retarget selection.
            if(next.revision!==catalog.revision){category=null;selectedKey='';confirmed=false;}
            catalog=next;
            const {categories,rows}=next;
            if(category!==null&&!categories.some(c=>c.id===category))category=null;
            if(!rows.some(r=>r.key===selectedKey)){selectedKey='';confirmed=false;}
        }catch{if(!destroyed&&request===generation){clearTimeout(timeout);fail();}}
    }
    addListernEvent('phoneGpsLoad',updateCatalog);
    // The native client passes the complete scoped snapshot in setOpen.
    onMount(()=>{if(!initialCatalog)updateCatalog();});
    function close(){
        if(closing)return;
        closing=true;executeClient('client.navigation.close',session);
    }
    onDestroy(()=>{
        destroyed=true;generation++;clearTimeout(timeout);
        if(focused)executeClient('client.navigation.inputFocus',session,false);
        close();
    });
    function focusInput(){if(!focused){focused=true;executeClient('client.navigation.inputFocus',session,true);}}
    function blurInput(){if(focused){focused=false;executeClient('client.navigation.inputFocus',session,false);}}
    async function selectCategory(cat,event){
        previousFocus=event?.currentTarget;category=cat.id;selectedKey='';query='';confirmed=false;await tick();
        document.querySelector('#regal-navigation .nav-back')?.focus();
    }
    async function selectRow(row,event){
        previousFocus=event?.currentTarget;selectedKey=row.key;confirmed=false;await tick();
        document.querySelector('#regal-navigation .nav-back')?.focus();
    }
    async function back(){
        if(selectedKey){selectedKey='';confirmed=false;}else{category=null;query='';}
        await tick();if(previousFocus?.isConnected)previousFocus.focus({preventScroll:true});
        else document.querySelector('#regal-navigation .nav-search input')?.focus();
    }
    async function route(){
        if(!selected||confirmed||catalog.state!=='ready'||closing)return;
        confirmed=true;const key=selected.key,revision=catalog.revision;
        try{
            const result=JSON.parse(await executeClientAsync('navigation.setRoute',{session,revision,key}));
            if(destroyed||closing)return;
            if(key!==selectedKey||revision!==catalog.revision){confirmed=false;return;}
            if(result?.ok){close();return;}
        }catch{}
        if(!destroyed&&!closing){confirmed=false;load();}
    }
    function onKeyUp(event){if(event.key==='Escape'){event.preventDefault();close();}}
</script>

<svelte:window onkeyup={onKeyUp}/>
<section id="regal-navigation" aria-label="Навигатор">
    <header>
        {#if selectedKey||category!==null}<button type="button" class="nav-back" aria-label="Назад" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={back}>‹</button>{/if}
        <h2>{heading}</h2>
        <button type="button" class="nav-close" aria-label="Закрыть" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={close}>×</button>
    </header>
    {#if catalog.state==='error'}
        <p class="nav-empty" role="status">Не удалось загрузить навигатор</p>
        <button type="button" class="nav-primary" onclick={load}>Повторить</button>
    {:else if selected}
        <div class="nav-map"><MapPreview position={selected.pos} currentPosition={catalog.position} selected={true} zoom={0.45}/></div>
        <strong class="nav-distance">{distanceText(selected.dist)}</strong>
        <button type="button" class="nav-primary" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={route} disabled={confirmed}>{confirmed?'Передаём точку…':'Построить маршрут'}</button>
    {:else}
        <label class="nav-search">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="10.5" cy="10.5" r="6"/><path d="m15 15 5 5"/></svg>
            <input type="search" aria-label="Поиск места" placeholder="Поиск места" bind:value={query} onfocus={focusInput} onblur={blurInput}/>
        </label>
        <div class="nav-list" aria-label={category!==null||normalized?'Список мест':'Категории'}>
            {#if category!==null||normalized}
                {#each rows as row (row.key)}
                    <button class="nav-row" type="button" aria-label={'Место '+row.name} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={e=>selectRow(row,e)}>
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">{@html categoryIcon(row.categoryName)}</svg>
                        <span><strong>{row.name}</strong><small>{distanceText(row.dist)}</small></span><i aria-hidden="true">›</i>
                    </button>
                {:else}<p class="nav-empty" role="status">Нет подходящих мест</p>{/each}
            {:else}
                {#each catalog.categories as cat (cat.id)}
                    <button class="nav-row" type="button" data-keyboard-control aria-label={cat.name} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={e=>selectCategory(cat,e)}>
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">{@html categoryIcon(cat.name)}</svg>
                        <span>{cat.name}</span><i aria-hidden="true">›</i>
                    </button>
                {:else}<p class="nav-empty" role="status">Нет доступных категорий</p>{/each}
            {/if}
        </div>
    {/if}
</section>
