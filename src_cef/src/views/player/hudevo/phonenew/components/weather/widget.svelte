<script>
    import { executeClientAsyncToGroup } from 'api/rage';
    import { currentPage } from '../../stores';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import { addListernEvent } from 'api/functions';
    import { onMount,onDestroy } from 'svelte';
    import { parse,current,degrees } from 'api/weather-forecast.mjs';
    import { weatherName,getWeatherIdToName } from './data';
    import WeatherIcon from './icon.svelte';
    import './widget.sass';

    let currentWeather=null, generation=0, destroyed=false;
    async function refresh(){
        const request=++generation;
        try{
            const row=current(parse(await executeClientAsyncToGroup('getCurrentWeather')));
            if(!destroyed&&request===generation)currentWeather=row;
        }catch{if(!destroyed&&request===generation)currentWeather=null;}
    }
    addListernEvent('phoneWeatherWidget',refresh);
    onMount(refresh);
    onDestroy(()=>{destroyed=true;generation++;});
    $: label=weatherName[getWeatherIdToName(currentWeather?.weatherId,currentWeather?.hour)];
</script>
<button type="button" class="regal-weather-widget" aria-label="Открыть погоду" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>currentPage.set('weather')}>
    <span class="weather-widget-copy">
        <b>Лос-Сантос</b>
        <strong>{degrees(currentWeather?.temp)}</strong>
        <small>{label}</small>
    </span>
    <span class="weather-widget-icon"><WeatherIcon weatherId={currentWeather?.weatherId} hour={currentWeather?.hour}/></span>
</button>
