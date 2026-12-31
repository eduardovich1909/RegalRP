<script>
    import { onMount } from 'svelte';
    import Days from './elements/days.svelte';
    import CalendarArt from './elements/calendar-art.svelte';
    import CalendarIcon from './elements/calendar-icon.svelte';
    import { normalizeCalendar, formatCalendarRange, formatMinutes, weeklyProgress, WEEKLY_SLOT } from './elements/calendar.mjs';
    import { executeClient } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    export let onSetLoad;

    let rewardList = [];
    let loading=true;
    $: days=rewardList.filter(item=>item.day!==WEEKLY_SLOT);
    $: week=rewardList.find(item=>item.day===WEEKLY_SLOT);
    $: progress=weeklyProgress(week);
    const updateLoad = json => {
        try {
            rewardList=normalizeCalendar(JSON.parse(json));
        } catch { rewardList=[]; }
        loading=false;
        onSetLoad(false);
    };
    addListernEvent('rewardList.day.init', updateLoad);
    onMount(()=>{
        onSetLoad(true);
        executeClient('client.rewardslist.day.load');
    });
    const onTake = item => {
        if(item?.status===2)executeClient('client.rewardslist.day.take',item.day);
    };
</script>

<div class="rewards">
    {#if loading}<p class="regal-calendar-empty">Загрузка наград…</p>
    {:else if rewardList.length===0}<p class="regal-calendar-empty">Награды пока недоступны</p>
    {:else}
        <header class="regal-calendar-head">
            <strong>{formatCalendarRange(days)}</strong>
            <span>{days.filter(item=>item.status===1).length} / {days.length}</span>
        </header>
        <div class="regal-reward-grid">
            {#each days as item (item.day)}
                <Days {item} on:click={()=>onTake(item)}/>
            {/each}
        </div>
        {#if week}
            <article class="regal-calendar-weekly">
                <div class="regal-calendar-weekly-art"><CalendarArt item={week}/></div>
                <div class="regal-calendar-weekly-copy">
                    <strong>Еженедельная награда</strong>
                    {#if progress}<small>{Math.floor(progress.done/60)} ч {progress.done%60} мин / {Math.floor(progress.required/60)} ч</small>
                        <div class="regal-calendar-progress" role="progressbar" aria-label="Игровое время за неделю" aria-valuenow={progress.done} aria-valuemax={progress.required} aria-valuemin="0"><i style:width={progress.percent+'%'}></i></div>
                    {:else}<small>Игровое время недоступно</small>{/if}
                </div>
                {#if week.status===2}<button type="button" class="regal-calendar-claim" on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>onTake(week)}>Забрать награду</button>
                {:else if week.status===1}<span class="regal-calendar-weekly-state"><CalendarIcon name="check"/> Получено</span>
                {:else}<span class="regal-calendar-weekly-state"><CalendarIcon name="lock"/> {week.status===4?'Через '+formatMinutes(week.time):'Закрыто'}</span>{/if}
            </article>
        {/if}
    {/if}
</div>
