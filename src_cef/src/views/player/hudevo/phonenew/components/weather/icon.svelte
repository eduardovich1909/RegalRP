<script>
    import {getWeatherIdToName} from './data';
    export let weatherId;
    export let hour=12;
    $: kind=getWeatherIdToName(weatherId,hour);
    $: night=kind.startsWith('night');
    $: base=night?kind.slice(5):kind;
</script>
<svg viewBox="0 0 64 64" aria-hidden="true" focusable="false" class="regal-weather-symbol">
    {#if kind==='unknown'}<path d="M22 32h20" stroke="#a9adb5" stroke-width="4" stroke-linecap="round"/>
    {:else if kind==='sunny'}
        <circle cx="32" cy="32" r="13" fill="#FFD65B"/>
        {#each [0,45,90,135,180,225,270,315] as angle}
            <path d="M32 7v6" transform={'rotate('+angle+' 32 32)'} stroke="#FFD65B" stroke-width="4" stroke-linecap="round"/>
        {/each}
    {:else if kind==='night'}
        <path d="M39 10A23 23 0 1 0 54 46 22 22 0 0 1 39 10Z" fill="#d9e4f8"/>
    {:else}
        {#if night}<path d="M26 3A16 16 0 1 0 40 29 18 18 0 0 1 26 3Z" fill="#d9e4f8"/>
        {:else if weatherId===8}<circle cx="22" cy="17" r="13" fill="#FFD65B"/>{/if}
        <path d="M14 44a10 10 0 0 1-1-20 15.8 15.8 0 0 1 30-5 12.5 12.5 0 1 1 5 25H14Z" fill="#fff"/>
        {#if base==='snow'}
            {#each [18,33,48] as x,i}<g transform={'translate('+x+' '+(i===1?56:51)+')'} stroke="#bce9ff" stroke-width="2.1" stroke-linecap="round"><path d="M-5 0H5M0-5V5M-3.5-3.5L3.5 3.5M-3.5 3.5L3.5-3.5"/></g>{/each}
        {:else if base==='rain'}
            {#each [18,32,46] as x}<path d={'M'+x+' 49l-3 8'} stroke="#6dccff" stroke-width="3" stroke-linecap="round"/>{/each}
        {:else if base==='fog'}
            <path d="M14 50h35m-39 7h30" stroke="#d4d7dc" stroke-width="3" stroke-linecap="round"/>
        {:else if base==='thunder'}
            <path d="M35 42 23 54h10l-4 9 15-15H34z" fill="#FFD65B"/>
        {:else if base==='halloween'}
            <path d="M17 51h30" stroke="#d8a6f5" stroke-width="3" stroke-linecap="round"/>
        {/if}
    {/if}
</svg>
<style>
    .regal-weather-symbol{display:block;width:100%;height:100%;flex-shrink:0}
</style>
