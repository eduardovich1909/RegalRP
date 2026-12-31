<script>
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import WeatherIcon from './icon.svelte';
    import { executeClientAsyncToGroup } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { onMount,onDestroy } from 'svelte';
    import { weatherName,formatTime,getWeatherIdToName,weekdayNames } from './data';
    import { parse,current,snapshot,degrees,rangePosition } from 'api/weather-forecast.mjs';
    import './weather.sass';

    let forecast=null, fallback=[], destroyed=false, generation=0, loading=true;
    async function refresh(){
        const request=++generation;
        try{
            const value=snapshot(await executeClientAsyncToGroup('getWeatherForecast'));
            if(destroyed||request!==generation)return;
            if(value){
                if(!forecast||value.revision>=forecast.revision)forecast=value;
                fallback=[];loading=false;return;
            }
        }catch{}
        if(destroyed||request!==generation)return;
        // An older server may provide only the short forecast. Never invent days.
        try{
            const value=parse(await executeClientAsyncToGroup('getWeather'));
            if(destroyed||request!==generation)return;
            fallback=Array.isArray(value)?value.slice(0,6).map(current).filter(Boolean):[];
            forecast=null;
        }catch{if(!destroyed&&request===generation){fallback=[];forecast=null;}}
        if(!destroyed&&request===generation)loading=false;
    }
    addListernEvent('phoneWeatherForecast',refresh);
    onMount(refresh);
    onDestroy(()=>{destroyed=true;generation++;});
    $: currentWeather=forecast?.current||fallback[0]||null;
    $: kind=getWeatherIdToName(currentWeather?.weatherId,currentWeather?.hour);
    $: label=weatherName[kind];
    $: slots=forecast?[forecast.current,...forecast.slots]:fallback;
    $: days=forecast?.days||[];
    $: today=days.find(day=>day.date===forecast?.today)||null;
    $: rangeMin=days.length?Math.min(...days.map(day=>day.min)):0;
    $: rangeMax=days.length?Math.max(...days.map(day=>day.max)):0;
    function dayLabel(day){return day.date===forecast?.today?'Сегодня':weekdayNames[day.weekday]||'—';}
    function slotLabel(slot,i){return i===0?'Сейчас':formatTime(slot.hour)+':'+formatTime(slot.minute);}
    function position(day){return rangePosition(day,rangeMin,rangeMax)||{left:0,width:0};}
    function tempDot(day){
        const value=currentWeather?.temp;
        if(!Number.isFinite(value)||value<day.min||value>day.max)return null;
        return rangeMax===rangeMin?50:(value-rangeMin)/(rangeMax-rangeMin)*100;
    }
</script>

<div class="newphone__weather regal-weather-screen" data-weather={kind}>
    <div class="regal-weather-sky" aria-hidden="true"></div>
    <Header light={true}/>
    <div class="regal-weather-scroll">
        <div class="regal-weather-hero">
            <h2>Лос-Сантос</h2>
            <strong class="regal-weather-temp">{degrees(currentWeather?.temp)}</strong>
            <div class="regal-weather-condition">{loading?'Загрузка…':label}</div>
            {#if forecast?.overrideActive}
                <p class="weather-explanation">Режим администратора<br/>Температура не задана</p>
            {:else if today}
                <p class="weather-explanation">{today.complete?'':'Доступный прогноз: '}Макс.: {degrees(today.max)}, мин.: {degrees(today.min)}</p>
            {/if}
        </div>
        <section class="regal-weather-panel" aria-label="Погодные условия">
            <div class="weather-panel-heading"><h3>Погодные условия</h3><span>Температура (°C)</span></div>
            {#if forecast?.overrideActive}<p class="weather-explanation weather-panel-note">Будущий план действует после снятия режима.</p>{/if}
            <div class="weather-slots" role="region" tabindex="0" aria-label="Прокрутить прогноз по времени">
                {#each slots as slot,i}
                    <div class="weather-slot">
                        <span class:current={i===0}>{slotLabel(slot,i)}</span>
                        <div class="slot-symbol" title={weatherName[getWeatherIdToName(slot.weatherId,slot.hour)]}><WeatherIcon weatherId={slot.weatherId} hour={slot.hour}/></div>
                        <b>{degrees(slot.temp)}</b>
                    </div>
                {:else}
                    <p class="weather-no-data">Прогноз пока недоступен.</p>
                {/each}
            </div>
        </section>
        <section class="regal-weather-panel" aria-label="Прогноз на 7 дней">
            <div class="weather-panel-heading"><h3>Прогноз на 7 дней</h3></div>
            {#each days as day}
                <div class="weather-day">
                    <div class="weather-day-label"><span>{dayLabel(day)}</span>{#if !day.complete}<small>частично</small>{/if}</div>
                    <div class="day-symbol" title={weatherName[getWeatherIdToName(day.weatherId,12)]}><WeatherIcon weatherId={day.weatherId} hour={12}/></div>
                    <span class="weather-min">{degrees(day.min)}</span>
                    <div class="weather-range" aria-label={'От '+degrees(day.min)+' до '+degrees(day.max)}>
                        <span class="weather-fill" style:left={position(day).left+'%'} style:width={position(day).width+'%'}></span>
                        {#if day.date===forecast?.today&&tempDot(day)!==null}
                            <i style:left={tempDot(day)+'%'} aria-hidden="true"></i>
                        {/if}
                    </div>
                    <b>{degrees(day.max)}</b>
                </div>
            {:else}
                <p class="weather-no-data">Нет серверного прогноза по дням.</p>
            {/each}
        </section>
    </div>
    <HomeButton/>
</div>
