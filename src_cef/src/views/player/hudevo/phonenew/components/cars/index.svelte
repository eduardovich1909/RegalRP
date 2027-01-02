<script>
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import Car from './car.svelte';
    import List from './list.svelte';
    import { carKey, loadFavorites, saveFavorites } from './data';
    import { executeClientToGroup, executeClientAsyncToGroup } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { charUUID } from 'store/chars';
    import { onMount, onDestroy, tick } from 'svelte';
    import { get } from 'svelte/store';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './auto-plus.sass';

    const warm = window.regalAutoPlusSnapshot;
    let catalog = warm?.state==='ready' && warm.scope===get(charUUID) && warm.expiresAt>Date.now() && Array.isArray(warm.cars)
        ? {...warm,cars:warm.cars.filter(car=>carKey(car)&&typeof car.model==='string'&&typeof car.number==='string')}
        : {state:'loading',cars:[],scope:null,capacity:null,inGarage:false};
    let selectedKey = '';
    let favorites = [];
    let favoriteScope = null;
    let generation = 0;
    let destroyed = false;
    let timeout;
    let previousFocus;
    $: chosen = catalog.cars.find(car=>carKey(car)===selectedKey) || null;
    // Scope supplied by the actual server snapshot; no global favorites or
    // previous character fallback when the new identity is not yet known.
    $: currentScope = catalog.scope === $charUUID && Number.isSafeInteger(catalog.scope) && catalog.scope > 0 ? catalog.scope : null;
    $: if (currentScope !== favoriteScope) {
        favoriteScope = currentScope;
        favorites = loadFavorites(currentScope);
    }

    // Never render another character's cached catalog, even if a response
    // arrives during a character switch.
    $: if (catalog.state==='ready' && catalog.scope!==$charUUID) setFailure();
    function setFailure() { catalog={state:'error',cars:[],scope:null,capacity:null,inGarage:false}; selectedKey=''; }
    function load(force=false) {
        if(force===true){catalog = {state:'loading',cars:[],scope:null,capacity:null,inGarage:false};selectedKey='';}
        generation++;
        clearTimeout(timeout);
        timeout=setTimeout(()=>{if(!destroyed&&catalog.state==='loading')setFailure();},10000);
        executeClientToGroup(force===true?'cars.refresh':'cars.load');
        updateLoad();
    }
    async function updateLoad() {
        const request=++generation;
        try {
            const result=await executeClientAsyncToGroup('cars.catalogData');
            if(destroyed||request!==generation)return;
            const data=JSON.parse(result);
            if (!data || !Array.isArray(data.cars) || !['loading','ready','error'].includes(data.state)) throw Error('Invalid snapshot');
            if (data.state==='ready' && (!Number.isSafeInteger(data.scope) || data.scope<=0 || data.scope!==$charUUID)) throw Error('Wrong character');
            catalog = {...data,cars:data.state==='ready'?data.cars.filter(car=>carKey(car)&&typeof car.model==='string'&&typeof car.number==='string'):[]};
            if(catalog.state!=='loading')clearTimeout(timeout);
            if(!catalog.cars.some(car=>carKey(car)===selectedKey))selectedKey='';
        } catch {if(!destroyed&&request===generation){clearTimeout(timeout);setFailure();}}
    }
    addListernEvent('phoneCarsLoad', updateLoad);
    onMount(()=>load());
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);executeClientToGroup('cars.back');});

    async function select(car, event) {
        previousFocus=event?.currentTarget;
        selectedKey=carKey(car);
        executeClientToGroup('cars.detail',selectedKey);
        await tick();
        document.querySelector('#regal-auto-plus .ap-back')?.focus();
    }
    async function back() {
        selectedKey='';
        executeClientToGroup('cars.back');
        await tick();
        if (previousFocus?.isConnected) previousFocus.focus({preventScroll:true});
    }
    function toggleFavorite(car) {
        if(!favoriteScope)return;
        const key=carKey(car);if(!key)return;
        favorites=favorites.includes(key)?favorites.filter(i=>i!==key):[...favorites,key].slice(-200);
        saveFavorites(favoriteScope,favorites);
    }
</script>
<div id="regal-auto-plus" class="newphone__rent auto-plus">
    <Header />
    <div class="ap-content">
        <div class="ap-list-view" class:ap-hidden={!!chosen}>
            <div class="ap-heading"><h2>Auto Plus</h2></div>
            {#if catalog.state==='loading'}
                <div class="ap-empty" role="status">Загрузка транспорта…</div>
            {:else if catalog.state==='error'}
                <div class="ap-empty" role="status"><strong>Не удалось загрузить транспорт</strong><button class="ap-primary" type="button" onclick={()=>load(true)}>Повторить</button></div>
            {:else}
                <List cars={catalog.cars} capacity={catalog.capacity} {favorites} canFavorite={!!favoriteScope} onSelect={select} onFavorite={toggleFavorite}/>
            {/if}
        </div>
        {#if chosen}
            <Car selectedCar={chosen} inGarage={catalog.inGarage} refreshing={catalog.refreshing===true} revision={catalog.revision} onBack={back}/>
        {/if}
    </div>
    <HomeButton />
</div>
