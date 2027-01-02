<script>
    import { onMount } from 'svelte';
    import { onlineReward } from 'store/online-reward';
    import { charUUID } from 'store/chars';
    import {onlineRewardRows} from 'api/online-reward.mjs';
    import OnlineRewardDetail from './online-reward-detail.svelte';
    import './regal.css';
    import './fonts/style.css';
    import { format } from 'api/formatter';
    import { storeQuests, selectQuest } from 'store/quest';
    import { executeClient } from 'api/rage';
    import { getActors } from 'json/quests/quests.js';
    import CharacterIcon from '../../character-icon.svelte';
    import { getPng } from '../inventory/getPng';
    export let visible;
    let QuestsList = [];
    let quest = null;
    $: QuestsList = $storeQuests.filter(info => info.Desc);
    $: daily=$onlineReward?.state.enabled&&$onlineReward.state.uuid===$charUUID?$onlineReward:null;
    $: quest = QuestsList.find(q => q.ActorName === $selectQuest) || QuestsList[0] || null;
    onMount(()=>executeClient("client.regal.onlineReward.read"));
    const onRoute = entry => {
        if (visible && entry && QuestsList.includes(entry)) executeClient('client.quest.router', entry.ActorName);
    };
    const toggleDaily = () => {
        if (visible && daily) executeClient('client.regal.onlineReward.pin', !daily.pinned);
    };
    const onSelect = entry => {
        if (!visible || !entry || !QuestsList.includes(entry)) return;
        // Continue waiting for the authoritative selected state; empty is explicit unpin.
        executeClient('client.quest.selectQuest', entry.ActorName===$selectQuest?'':entry.ActorName);
    };
    const handleArrowKeys = event => {
        if (!visible || event.target?.closest?.('input,textarea,select,button,[contenteditable]')) return;
        if (event.keyCode === 13 && quest) onRoute(quest);
        if (event.keyCode === 90) {if(quest)onSelect(quest);else if(daily)toggleDaily();}
    };
    const itemInfo = id => window.getItem?.(id);
    const itemArt = id => { const info=itemInfo(id); return info ? getPng({ItemId:id,Data:''},info) : ''; };
    const actorName = actor => {try{return getActors(actor)?.name||'';}catch(_){return '';}};
    const percent = entry => Math.round(100*Math.min(entry.Stage,entry.Tasks.length)/entry.Tasks.length);
</script>
<svelte:window onkeyup={handleArrowKeys} />
<div id="questsnewlist" class="regal-quest-layout regal-quest-cards">
    {#if daily}
        <OnlineRewardDetail snapshot={daily} togglePin={toggleDaily}/>
    {/if}
    {#each QuestsList as entry (entry.ActorName)}
        <section class="regal-quest-detail regal-quest-card" class:pinned={entry.ActorName===$selectQuest}>
            <header class="regal-quest-hero">
                <div class="regal-quest-heading">
                    <div class="regal-quest-heading-text">
                        <h2>{entry.Title}</h2>
                        {#if actorName(entry.ActorName)}<p>{actorName(entry.ActorName)}</p>{/if}
                    </div>
                    <span class="regal-quest-card-icon"><CharacterIcon name="quests"/></span>
                </div>
                <p class="regal-quest-description">{entry.Desc}</p>
                <div class="regal-quest-progress"><span>{entry.Stage} / {entry.Tasks.length} этапов</span><strong>{percent(entry)}%</strong><div><i style:width={percent(entry)+'%'}></i></div></div>
            </header>
            <section class="regal-quest-steps"><h3>Цели</h3>
                {#each entry.Tasks as task,index}
                    <div class="regal-quest-step" class:done={index<entry.Stage} class:current={index===entry.Stage}>
                        <span class="regal-quest-step-index" aria-hidden="true">
                            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">
                            {#if index<entry.Stage}<path d="m6 12 4 4 8-8"/>{:else}<circle cx="12" cy="12" r="7"/>{#if index===entry.Stage}<circle cx="12" cy="12" r="2.5" fill="currentColor" stroke="none"/>{/if}{/if}
                            </svg>
                        </span>
                        <div><strong>{String(task).replace(/^\d+\.\s*/,'')}</strong></div>
                    </div>
                {/each}
                {#if entry.Objective&&entry.Stage===entry.Tasks.length}
                    <div class="regal-quest-step current"><span class="regal-quest-step-index"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor"><circle cx="12" cy="12" r="7"/><circle cx="12" cy="12" r="2.5" fill="currentColor"/></svg></span><div><strong>{entry.Objective}</strong></div></div>
                {/if}
            </section>
            {#if entry.Reward&&(entry.Reward.Money||entry.Reward.Exp||entry.Reward.Items?.length)}
                <section class="regal-quest-rewards"><h3>Награда</h3>
                    <div class="regal-quest-reward-grid">
                        {#if entry.Reward.Money}<div><span class="regal-quest-reward-art">$</span><strong>${format('money',entry.Reward.Money)}</strong></div>{/if}
                        {#if entry.Reward.Exp}<div><span class="regal-quest-reward-art"><svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"><path d="m16 2 3.8 9.9 10.6.7-8.2 6.7 2.7 10.3-8.9-5.8-8.9 5.8 2.7-10.3-8.2-6.7 10.6-.7Z"/></svg></span><strong>+{entry.Reward.Exp} XP</strong></div>{/if}
                        {#each (entry.Reward.Items || []) as id}
                            <div class="regal-quest-item"><span class="regal-quest-reward-art">{#if itemArt(id)}<img src={itemArt(id)} alt=""/>{:else}<span class={itemInfo(id)?.Icon || 'questsnewdialogicon-exp'}></span>{/if}</span><strong>{itemInfo(id)?.Name || 'Предмет'}</strong></div>
                        {/each}
                    </div>
                </section>
            {/if}
            <footer class="regal-quest-actions">
                <button type="button" class="regal-quest-action" onclick={()=>onRoute(entry)}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="m3 11 18-8-8 18-2-8-8-2Z"/></svg>Маршрут</button>
                <button type="button" class="regal-quest-action" class:quest-pin-active={entry.ActorName===$selectQuest} aria-pressed={entry.ActorName===$selectQuest} onclick={()=>onSelect(entry)}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="m8 3 8 0-1 6 4 4v2H5v-2l4-4-1-6Zm4 12v6"/></svg>{entry.ActorName===$selectQuest?'Открепить':'Закрепить'}</button>
            </footer>
        </section>
    {/each}
    {#if !QuestsList.length&&!daily}
        <section class="regal-quest-empty"><CharacterIcon name="quests"/><h2>Нет активных заданий</h2><p>Новые задания появятся здесь после их получения.</p></section>
    {/if}
</div>
