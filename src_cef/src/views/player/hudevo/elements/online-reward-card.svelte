<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {onlineRewardCard,rewardResetLabel} from 'api/online-reward.mjs';
    let {state}=$props();
    let card=$derived(onlineRewardCard(state));
    let reset=$derived(rewardResetLabel(state));
</script>
{#if card}
<div class="hudevo__quest regal-online-reward-card" class:completed={card.status==='complete'} aria-label="Ежедневная активность" data-reward-day={state.rewardDay} data-reward-status={card.status} title={reset?'Сброс '+reset:undefined}>
    <div class="regal-online-reward-main">
        <div class="regal-online-reward-title">Бесплатная награда</div>
        <div class="regal-online-reward-value">
            <span class="regal-online-reward-stage" aria-label={'Получено '+card.awarded+' из '+card.total+' наград'}>{card.awarded}/{card.total}</span>
            <span class="regal-online-reward-divider" aria-hidden="true"></span>
            <strong class="regal-online-reward-amount"><CurrencyIcon size="18px"/> +{card.amount} <span>RC</span></strong>
        </div>
    </div>
    <div class="regal-online-reward-time">
        {#if card.status==='complete'}
            <svg class="regal-online-reward-check" viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m5 12 4.4 4.4L19 7" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"/></svg>
            <span class="regal-online-reward-caption">Получено</span>
        {:else}
            <strong class="regal-online-reward-countdown" aria-label={'Осталось активного времени '+card.remainingText}>{card.remainingText}</strong>
            <span class="regal-online-reward-caption" class:paused={card.status==='paused'}>{card.status==='paused'?'Пауза':card.status==='pending'?'Ожидается':'Осталось'}</span>
        {/if}
    </div>
</div>
{/if}
<style>
.regal-online-reward-card{font-family:'Regal Inter',Inter,Arial,sans-serif;width:clamp(245px,15.9vw,305px);box-sizing:border-box;color:#fff;display:grid!important;grid-template-columns:minmax(0,1fr) clamp(85px,5.4vw,104px);align-items:stretch!important;text-align:left;padding:0;gap:0;background:linear-gradient(115deg,rgba(12,29,23,.92),rgba(10,15,13,.82) 51%,rgba(5,8,7,.9));border-radius:9px;overflow:hidden;text-shadow:0 1px 2px #030405;box-shadow:none;min-height:clamp(59px,3.65vw,70px)}
.regal-online-reward-main{padding:clamp(9px,.62vw,12px);display:flex;flex-direction:column;justify-content:center;gap:6px;min-width:0}
.regal-online-reward-title{font-size:clamp(11px,.74vw,14px);font-weight:700;white-space:nowrap;line-height:1.2;color:#f6f9f7;letter-spacing:-.01em}
.regal-online-reward-value{display:flex;align-items:center;gap:8px;white-space:nowrap;line-height:1}
.regal-online-reward-stage{font-size:clamp(11px,.72vw,14px);font-weight:650;color:#a6d9b7;font-variant-numeric:tabular-nums}
.regal-online-reward-divider{height:13px;width:1px;background:#ffffff32}
.regal-online-reward-amount{font-size:clamp(15px,1.01vw,19px);font-weight:750;color:#fff;letter-spacing:-.02em;font-variant-numeric:tabular-nums}
.regal-online-reward-amount span{font-size:.76em;font-weight:650}
.regal-online-reward-time{display:flex;flex-direction:column;align-items:center;justify-content:center;border-left:1px solid #ffffff18;background:#0003;gap:4px;padding:7px 5px;text-align:center;min-width:0}
.regal-online-reward-countdown{font-size:clamp(16px,1.08vw,21px);font-weight:750;line-height:1.1;font-variant-numeric:tabular-nums;letter-spacing:-.02em;white-space:nowrap}
.regal-online-reward-caption{font-size:clamp(10px,.62vw,12px);line-height:1;font-weight:550;color:#bac8c0}
.regal-online-reward-caption.paused{color:#e8d39b}
.regal-online-reward-check{width:clamp(19px,1.35vw,26px);height:clamp(19px,1.35vw,26px);color:#a6d9b7}
.completed .regal-online-reward-countdown{color:#a6d9b7}
</style>
