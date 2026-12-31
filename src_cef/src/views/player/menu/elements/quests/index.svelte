<script>
    import { translateText } from 'lang';
    import './regal.css';
    import './fonts/style.css';
    import { format } from 'api/formatter';
    import { storeQuests, selectQuest } from 'store/quest';
    import { executeClient } from 'api/rage';
    import CharacterIcon from '../../character-icon.svelte';
    import { getPng } from '../inventory/getPng';
    export let visible;
    let selectedActor = null;
    let QuestsList = [];
    let quest = null;
    $: QuestsList = $storeQuests.filter(info => info.Desc);
    $: quest = QuestsList.find(q => q.ActorName === selectedActor) || QuestsList.find(q => q.ActorName === $selectQuest) || QuestsList[0] || null;
    const onRoute = () => {
        if (visible && quest) executeClient('client.quest.router', quest.ActorName);
    };
    const onSelect = () => {
        if (!visible || !quest) return;
        window.questStore.selectQuest(quest.ActorName);
        executeClient('client.quest.selectQuest', quest.ActorName);
        window.notificationAdd(2, 9, translateText('player1','Вы сменили закрепленный квест.'), 3000);
    };
    const handleArrowKeys = event => {
        if (!visible || !quest || event.target?.closest?.('input,textarea,select,[contenteditable]')) return;
        if (event.keyCode === 13 && !event.target?.closest?.('button')) onRoute();
        if (event.keyCode === 90) onSelect();
    };
    const itemInfo = id => window.getItem?.(id);
    const itemArt = id => { const info=itemInfo(id); return info ? getPng({ItemId:id,Data:''},info) : ''; };
</script>
<svelte:window on:keyup={handleArrowKeys} />
<div id="questsnewlist" class="regal-quest-layout">
    <aside class="regal-quest-list">
        <div class="regal-quest-list-header"><h2>Активные задания</h2><span>{QuestsList.length}</span></div>
        {#each QuestsList as entry (entry.ActorName)}
            <button type="button" class="regal-quest-entry" class:active={quest===entry} aria-pressed={quest===entry} on:click={()=>selectedActor=entry.ActorName}>
                <span class="regal-quest-entry-icon"><CharacterIcon name="quests"/></span>
                <span><strong>{entry.Title}</strong><small>{Math.min(entry.Stage,entry.Tasks.length)} из {entry.Tasks.length} этапов</small></span>
                <span class="regal-quest-arrow">›</span>
            </button>
        {/each}
        {#if !QuestsList.length}<p>Список пока пуст</p>{/if}
    </aside>
    {#if quest}
    <section class="regal-quest-detail">
        <header class="regal-quest-hero">
            <div class="regal-quest-kicker"><span></span>{quest.ActorName===$selectQuest?'Закреплённое задание':'Задание'}</div>
            <h2>{quest.Title}</h2><p>{quest.Desc}</p>
            <div class="regal-quest-progress"><span>Прогресс</span><strong>{quest.Stage} / {quest.Tasks.length}</strong><div><i style:width={100*quest.Stage/quest.Tasks.length+'%'}></i></div></div>
        </header>
        <section class="regal-quest-steps"><h3>Этапы задания</h3>
            {#each quest.Tasks as task,index}
                <div class="regal-quest-step" class:done={index<quest.Stage} class:current={index===quest.Stage}>
                    <span class="regal-quest-step-index" aria-hidden="true">
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">
                        {#if index<quest.Stage}<path d="m6 12 4 4 8-8"/>{:else}<circle cx="12" cy="12" r="7"/>{#if index===quest.Stage}<circle cx="12" cy="12" r="2.5" fill="currentColor" stroke="none"/>{/if}{/if}
                        </svg>
                    </span>
                    <div><strong>{String(task).replace(/^\d+\.\s*/,'')}</strong><small>{index<quest.Stage?'Выполнено':index===quest.Stage?'Текущая задача':'Ожидает'}</small></div>
                </div>
            {/each}
        </section>
        {#if quest.Reward}
            <section class="regal-quest-rewards"><h3>Награда</h3>
                <div class="regal-quest-reward-grid">
                    {#if quest.Reward.Money}<div><span class="regal-quest-reward-art">$</span><strong>${format('money',quest.Reward.Money)}</strong></div>{/if}
                    {#if quest.Reward.Exp}<div><span class="regal-quest-reward-art"><svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"><path d="m16 2 3.8 9.9 10.6.7-8.2 6.7 2.7 10.3-8.9-5.8-8.9 5.8 2.7-10.3-8.2-6.7 10.6-.7Z"/></svg></span><strong>+{quest.Reward.Exp} XP</strong></div>{/if}
                    {#each (quest.Reward.Items || []) as id}
                        <div class="regal-quest-item"><span class="regal-quest-reward-art">{#if itemArt(id)}<img src={itemArt(id)} alt=""/>{:else}<span class={itemInfo(id)?.Icon || 'questsnewdialogicon-exp'}></span>{/if}</span><strong>{itemInfo(id)?.Name || 'Предмет'}</strong></div>
                    {/each}
                </div>
            </section>
        {/if}
        <footer class="regal-quest-actions">
            <button type="button" class="regal-quest-action primary" on:click={onRoute}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="m3 11 18-8-8 18-2-8-8-2Z"/></svg>Построить маршрут <kbd>ENTER</kbd></button>
            <button type="button" class="regal-quest-action" on:click={onSelect}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="m8 3 8 0-1 6 4 4v2H5v-2l4-4-1-6Zm4 12v6"/></svg>{quest.ActorName===$selectQuest?'Закреплено':'Закрепить'} <kbd>Z</kbd></button>
        </footer>
    </section>
    {:else}
        <section class="regal-quest-empty"><CharacterIcon name="quests"/><h2>Нет активных заданий</h2><p>Новые задания появятся здесь после их получения.</p></section>
    {/if}
</div>
