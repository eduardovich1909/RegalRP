<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { serverDateTime } from 'store/server';
    import { GetTime, TimeFormat } from 'api/moment';
    import { executeClientAsyncToGroup } from 'api/rage';
    import { currentPage, selectNumber } from '../stores';
    import { currentView } from './calls/stores';
    import { weatherName, getWeatherIdToName } from './weather/data';
    import { current as weatherCurrent, degrees } from 'api/weather-forecast.mjs';
    import { addListernEvent } from 'api/functions';
    import Header from './header.svelte';
    import AppIcon from './appicon.svelte';
    import { onMount, onDestroy } from 'svelte';
    const wallpapers=Array.from({length:7},(_,i)=>document.cloud+`img/iphone/wallpapers/${i+1}.svg`);
    let background=wallpapers[0], unread=null, missed=null, weather=null, destroyed=false;
    function parse(value){
        try{return typeof value==='string'?JSON.parse(value):value;}catch{return null;}
    }
    const unlock=()=>currentPage.set('mainmenu');
    const openMessages=()=>{selectNumber.set(null);currentPage.set('messages');};
    const openCalls=()=>{selectNumber.set(null);currentView.set('recent');currentPage.set('call');};
    let weatherGeneration=0;
    async function refreshWeather(){
        const request=++weatherGeneration;
        try{const row=weatherCurrent(parse(await executeClientAsyncToGroup('getCurrentWeather')));if(!destroyed&&request===weatherGeneration)weather=row;}
        catch{if(!destroyed&&request===weatherGeneration)weather=null;}
    }
    addListernEvent('phoneWeatherLock',refreshWeather);
    onMount(()=>{
        executeClientAsyncToGroup('settings.wallpaper').then(value=>{if(!destroyed&&wallpapers.includes(value))background=value;}).catch(()=>{});
        executeClientAsyncToGroup('getMessages').then(value=>{const rows=parse(value);if(!destroyed&&Array.isArray(rows))unread=rows.filter(row=>row&&!row.IsMe&&row.Status===false).length;}).catch(()=>{});
        executeClientAsyncToGroup('getRecents').then(value=>{const rows=parse(value);if(!destroyed&&Array.isArray(rows))missed=rows.filter(row=>row&&row.isCall===false&&row.duration===0).length;}).catch(()=>{});
        refreshWeather();
    });
    onDestroy(()=>{destroyed=true;});
    $: weatherLabel=weather?weatherName[getWeatherIdToName(weather.weatherId,weather.hour)]||'Погода':'';
</script>
<div class="newphone__background regal-phone-lock" style:background-image={`url(${JSON.stringify(background)})`}>
    <Header light={true}/>
    <button class="regal-lock-clock" aria-label="Разблокировать телефон" type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={unlock}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><rect x="6" y="10" width="12" height="9" rx="2"/><path d="M8.5 10V7a3.5 3.5 0 1 1 7 0v3"/></svg>
        <span>{GetTime($serverDateTime).locale('ru').format('dddd, D MMMM')}</span>
        <strong>{TimeFormat($serverDateTime,'H:mm')}</strong>
    </button>
    <div class="regal-lock-cards">
        {#if weather}
            <button type="button" class="regal-lock-card" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>currentPage.set('weather')} aria-label="Открыть погоду">
                <AppIcon app="weather"/><span><b>Лос-Сантос</b><small>{weatherLabel}</small></span><strong>{degrees(weather.temp)}</strong>
            </button>
        {/if}
        {#if unread>0}
            <button type="button" class="regal-lock-card" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={openMessages}>
                <AppIcon app="messages"/><span><b>Сообщения</b><small>Непрочитанных: {unread}</small></span><strong>{unread}</strong>
            </button>
        {/if}
        {#if missed>0}
            <button type="button" class="regal-lock-card" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={openCalls}>
                <AppIcon app="call"/><span><b>Телефон</b><small>Пропущенные звонки: {missed}</small></span><strong>{missed}</strong>
            </button>
        {/if}
    </div>
    <button class="regal-lock-unlock" type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={unlock}>Нажмите, чтобы разблокировать<span class="regal-home-indicator"></span></button>
</div>
