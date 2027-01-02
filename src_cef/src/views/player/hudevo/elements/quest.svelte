<script>
    import { fly } from 'svelte/transition';
    import { onMount } from 'svelte';
    import { onlineReward } from 'store/online-reward';
    import { charUUID } from 'store/chars';
    import { executeClient } from 'api/rage';
    import OnlineRewardCard from './online-reward-card.svelte';
    import { storeQuests, selectQuest } from 'store/quest';
    import keys from 'store/keys';
    import keysName from 'json/keys.js';
    import { isHelp } from 'store/hud';
    import { activeKey } from 'api/hud-chat-layout.mjs';

    // Both interfaces read the same projected snapshot; no stale subscription
    // or competing native marker rebuild is owned by this component.
    $: quest = typeof $selectQuest === 'string'
        ? $storeQuests.find(q => q.ActorName === $selectQuest) || null
        : null;
    $: rewardState=$onlineReward?.pinned&&$onlineReward.state.enabled&&$onlineReward.state.uuid===$charUUID?$onlineReward.state:null;
    onMount(()=>executeClient('client.regal.onlineReward.read'));
    $: key=activeKey($keys[63],keysName);
    $: progress=quest && Array.isArray(quest.Tasks) && quest.Tasks.length>0 && Number.isInteger(quest.Stage) && quest.Stage>=0 && quest.Stage<quest.Tasks.length ? {current:quest.Stage+1,total:quest.Tasks.length}:null;
</script>

{#if $isHelp && (rewardState || (quest && quest.Objective))}
    <div class="hudevo__quests" in:fly={{ y: 50, duration: 500 }} out:fly={{ y: 50, duration: 250 }}>
        {#if rewardState}<OnlineRewardCard state={rewardState}/>{/if}
        {#if quest && quest.Objective}<div class="hudevo__quest regal-quest">
            <div class="regal-quest-title">{quest.Title}</div>
            <div class="regal-quest-objective">{quest.Objective.replace(/^\d+\.\s*/, '')}</div>
            {#if progress}<div class="regal-hud-quest-progress" data-quest-stage><span class="regal-quest-segments">{#each Array(progress.total) as _,i}<i class:current={i===progress.current-1} class:done={i<progress.current-1}></i>{/each}</span><span>{progress.current}/{progress.total}</span></div>{/if}
            {#if key}<div class="regal-quest-hint"><span>{key}</span> Задания</div>{/if}
        </div>{/if}
    </div>
{/if}
<style>
.regal-quest {font-family:'Regal Inter',Inter,Arial,sans-serif;align-items:stretch!important;width:clamp(245px,15.9vw,305px);text-align:left;gap:8px;background:rgba(0,0,0,.6);border-radius:10px;padding:0 12px 12px;overflow:hidden;text-shadow:0 1px 2px #030405;}
.regal-quest-title {margin:0 -12px;padding:11px 12px;background:linear-gradient(to top,#a37a23 0%,#49370c 60%,#08090c 100%);font-size:clamp(15px,1vw,19px);font-weight:700;line-height:1.3;color:#fff;text-shadow:none;}
.regal-quest-objective {font-size:clamp(13px,.85vw,16px);font-weight:400;line-height:1.3;color:#fff;display:flex;align-items:center;gap:8px;}
.regal-quest-objective::before {content:"";width:5px;height:5px;border-radius:50%;background:#e7bf55;flex-shrink:0;}
.regal-hud-quest-progress {display:flex;align-items:center;gap:8px;font-size:clamp(10px,.65vw,12px);padding-left:12px;color:#d1d4d9;}
.regal-quest-segments {display:flex;gap:4px;flex:1;min-width:0;}
.regal-quest-segments i {height:3px;flex:1;background:rgba(255,255,255,.25);border-radius:2px;}
.regal-quest-segments i.current {background:#64aaff;}
.regal-quest-segments i.done {background:rgba(100,170,255,.7);}
.regal-quest-hint {font-size:clamp(10px,.68vw,13px);color:#d1d4d9;padding-left:12px;}
.regal-quest-hint span {background:rgba(0,0,0,.6);padding:2px 6px;border:1px solid rgba(255,255,255,.35);border-radius:4px;color:#fff;}
</style>
