<script>
    import { onMount, onDestroy } from 'svelte';
    import { charUUID } from 'store/chars';
    import Days from './elements/days.svelte';
    import CalendarArt from './elements/calendar-art.svelte';
    import CalendarIcon from './elements/calendar-icon.svelte';
    import { normalizeCalendar, formatCalendarRange, formatMinutes, weeklyProgress, WEEKLY_SLOT } from './elements/calendar.mjs';
    import { executeClient } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    export let onSetLoad;

    let receivedRows = [], snapshotActor=0;
    // Clear on each identity transition (including slots→same character),
    // rather than merely hiding a previous actor's calendar.
    const unsubscribeActor=charUUID.subscribe(()=>{receivedRows=[];snapshotActor=0;});
    onDestroy(unsubscribeActor);
    $: rewardList=snapshotActor===$charUUID && $charUUID>0 ? receivedRows : [];
    $: days=rewardList.filter(item=>item.day!==WEEKLY_SLOT);
    $: week=rewardList.find(item=>item.day===WEEKLY_SLOT);
    $: progress=weeklyProgress(week);
    const updateLoad = json => {
        try {
            const snapshot=JSON.parse(json);
            if(snapshot.actor!==$charUUID || !$charUUID)return;
            snapshotActor=snapshot.actor;
            receivedRows=snapshot.state==='ready'?normalizeCalendar(snapshot.rows):[];
        } catch { receivedRows=[];snapshotActor=0; }
        onSetLoad(false);
    };
    addListernEvent('rewardList.day.init', updateLoad);
    onMount(()=>executeClient('client.rewardslist.day.load'));
    onDestroy(()=>executeClient('client.rewardslist.day.close'));
    const onTake = item => {
        if(item?.status===2)executeClient('client.rewardslist.day.take',item.day);
    };
</script>

<div class="rewards">
    {#if rewardList.length===0}<p class="regal-calendar-empty">Награды пока недоступны</p><button type="button" class="regal-calendar-claim" on:click={()=>executeClient('client.rewardslist.day.load')}>Повторить</button>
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
