<script>
    import { fly } from 'svelte/transition';
    import './main.sass';
    import { storeSettings } from 'store/settings';
    import { executeClient } from 'api/rage';

    let notifications = [];
    export let night;
    const paths = {
        alert: 'M18 8a6 6 0 0 0-12 0c0 7-3 8-3 9h18c0-1-3-2-3-9M10 21h4',
        information: 'M12 11v6M12 7h.01M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0',
        warning: 'M12 3 2 20h20L12 3ZM12 9v5M12 17h.01',
        error: 'M8 8l8 8M16 8l-8 8M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0',
        success: 'm7 12 3 3 7-7M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0'
    };
    const kind = value => Object.hasOwn(paths,value) ? value : 'information';

    window.notification = json => {
        if (!json) { notifications=[]; return; }
        notifications = JSON.parse(json);
    };
    window.notificationAdd = (type, _, msg, time) => executeClient("notify", type, _, msg, time);
    const onDelete = index => executeClient("notifyClear", index);
    const duration = n => n.percent === 0 ? Math.max(0,Number.isFinite(n.endtime)&&n.endtime>0?n.endtime-Date.now():n.timeout) : 0;
</script>

{#if notifications.length}
    <div class="regal-notifications" class:night={night}>
        {#each notifications.slice(0,Math.max(1,$storeSettings.notifCount)) as notification, index}
            <div class="regal-notification-card {kind(notification.type)}" in:fly={{y:12,duration:180}} out:fly={{y:12,duration:180}} on:click={() => onDelete(index)}>
                <svg class="regal-notification-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d={paths[kind(notification.type)]}/></svg>
                <div class="regal-notification-text">{@html notification.elements}</div>
                <div class="regal-notification-timer"><span style="width:{notification.percent}%;transition-duration:{duration(notification)}ms"></span></div>
            </div>
        {/each}
    </div>
{/if}
