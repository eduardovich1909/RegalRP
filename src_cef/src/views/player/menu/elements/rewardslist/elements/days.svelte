<script>
    import { daysName, statusType } from './data';
    import { formatDay, formatMinutes } from './calendar.mjs';
    import CalendarIcon from './calendar-icon.svelte';
    import CalendarArt from './calendar-art.svelte';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    export let item;
</script>
<div class="regal-calendar-column">
    <div class="regal-calendar-weekday">{daysName[item.day]}</div>
    <div class="reward__element regal-calendar-day" class:current={item.status===statusType.time||item.status===statusType.receive} class:locked={item.status===statusType.none||item.status===statusType.skip}>
        <div class="regal-calendar-date"><strong>{formatDay(item.date)}</strong>{#if item.status===statusType.received}<span aria-hidden="true"><CalendarIcon name="check"/></span>{/if}</div>
        <div class="regal-calendar-art"><CalendarArt {item}/></div>
        {#if item.status===statusType.received}
            <span class="regal-calendar-state">Получено</span>
        {:else if item.status===statusType.skip}
            <span class="regal-calendar-state">Пропущено</span>
        {:else if item.status===statusType.receive}
            <button type="button" class="regal-calendar-claim" on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click>Забрать награду</button>
        {:else if item.status===statusType.time}
            <span class="regal-calendar-state">Через {formatMinutes(item.time)}</span>
        {:else}
            <span class="regal-calendar-state">Закрыто</span>
        {/if}
    </div>
</div>
