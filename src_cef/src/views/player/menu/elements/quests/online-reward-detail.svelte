<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {onlineRewardRows,rewardResetLabel} from 'api/online-reward.mjs';
    let {snapshot,togglePin}=$props();
    let state=$derived(snapshot.state);
    let rows=$derived(onlineRewardRows(state));
    let reset=$derived(rewardResetLabel(state));
</script>
<section class="regal-quest-detail" aria-label="Ежедневная активность">
    <header class="regal-quest-hero">
        <div class="regal-quest-kicker"><span></span>{snapshot.pinned?'Закреплённое задание':'Задание'}</div>
        <h2>Ежедневная активность</h2>
        <p>Награды начисляются автоматически за активное время в игре.</p>
        <p>Сброс {reset}</p>
    </header>
    <section class="regal-quest-steps"><h3>Награды</h3>
        {#each rows as row}
            <div class={'regal-quest-step'+(row.claimed?' done':'')}>
                <span class="regal-quest-step-index" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9">{#if row.claimed}<path d="m6 12 4 4 8-8"/>{:else}<circle cx="12" cy="12" r="7"/>{/if}</svg></span>
                <div style="flex:1"><strong>{row.goal} мин — <CurrencyIcon size="1em"/> +{row.amount} RC</strong><small>{row.claimed?'Получено':row.minutes+' / '+row.goal+' мин'}</small><div class="regal-quest-progress"><div><i style:width={row.fraction*100+'%'}></i></div></div></div>
            </div>
        {/each}
    </section>
    <footer class="regal-quest-actions"><button type="button" class="regal-quest-action" onclick={togglePin}>{snapshot.pinned?'Открепить':'Закрепить'}</button></footer>
</section>
