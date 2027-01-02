<script>
    import {onlineRewardRows,rewardResetLabel} from 'api/online-reward.mjs';
    let {state}=$props();
    let rows=$derived(onlineRewardRows(state));
    let reset=$derived(rewardResetLabel(state));
</script>
{#if rows.length}
<div class="hudevo__quest regal-online-reward-card" aria-label="Ежедневная активность" data-reward-day={state.rewardDay}>
    <div class="regal-online-reward-title">Ежедневная активность</div>
    {#each rows as row}
        <div class="regal-online-reward-line" data-goal={row.goal} data-claimed={row.claimed}>
            <span>{row.claimed?'✓ '+row.goal+' мин':row.minutes+' / '+row.goal+' мин'}</span>
            <strong>+{row.amount} RB</strong>
        </div>
        <div class="regal-online-reward-track" role="progressbar" aria-label={row.goal+' минут активной игры'} aria-valuemin="0" aria-valuemax={row.goal} aria-valuenow={row.minutes}>
            <i style:width={row.fraction*100+'%'} class={row.claimed?'claimed':''}></i>
        </div>
    {/each}
    <div class="regal-online-reward-meta">
        {#if rows.every(r=>r.claimed)}<span>Награды получены</span>{:else if !state.active}<span>Приостановлено</span>{/if}
        {#if reset}<span>Сброс {reset}</span>{/if}
    </div>
</div>
{/if}
<style>
.regal-online-reward-card{font-family:'Regal Inter',Inter,Arial,sans-serif;width:clamp(245px,15.9vw,305px);box-sizing:border-box;color:#fff;background:rgba(0,0,0,.65);align-items:stretch!important;text-align:left;padding:0 12px 9px;border-radius:10px;gap:5px;overflow:hidden;text-shadow:0 1px 2px #030405}
.regal-online-reward-title{margin:0 -12px 3px;padding:9px 12px;font-size:clamp(14px,.95vw,18px);font-weight:700;background:linear-gradient(to top,#a37a23,#49370c 60%,#08090c);line-height:1.25;text-shadow:none}
.regal-online-reward-line{display:flex;align-items:center;justify-content:space-between;gap:8px;font-size:clamp(11px,.72vw,14px);line-height:1.2}
.regal-online-reward-line strong{font-weight:650;color:#fff;white-space:nowrap}
.regal-online-reward-track{height:3px;background:rgba(255,255,255,.23);border-radius:3px;overflow:hidden}
.regal-online-reward-track i{display:block;height:100%;background:#70aaff;border-radius:3px}
.regal-online-reward-track i.claimed{background:#a5c8a9}
.regal-online-reward-meta{display:flex;justify-content:space-between;gap:6px;font-size:clamp(10px,.65vw,12px);color:#c5c8cd;line-height:1.2}
.regal-online-reward-meta span:last-child{margin-left:auto}
</style>
