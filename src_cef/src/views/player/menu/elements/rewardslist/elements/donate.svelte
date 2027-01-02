<script>
    import {currencyRewardText} from 'api/regal-currency.mjs';
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { translateText } from 'lang'
    import { daysName, getPngUrl, getTypeToTitle, statusType, getTimeFromMins } from './data'
    import { format } from 'api/formatter'
    export let item;

</script>

<div class="reward__element" class:current={item.status===statusType.time || item.status===statusType.receive}>
    <div class="box-column">
        <div class="reward__element_title">{item.type===3?currencyRewardText(item.desc):item.desc}</div>
        <div class="reward__element_subtitle">{translateText('player1', 'Пополнение на')} {format("money", item.maxDonate)} RC</div>
    </div>
    <div class="reward__element_box">
        <div class="reward__element_reward">
            <span class="tooltiptext">{getTypeToTitle (item.type, item.itemId)}</span>
            {#if item.type===3}<CurrencyIcon variant="art" size="52px" label="Regal Coins"/>{:else if item.type===2}<span class="regal-reward-currency">$</span>{:else}<div class="reward__element_img" style="background-image: url({getPngUrl (item)})"></div>{/if}
        </div>
    </div>

    {#if item.status === statusType.received}
        <div class="reward__element_button regal-reward-state taked">
            {translateText('player1', 'Получено')}
        </div>
    {:else if item.status === statusType.receive}
        <button type="button" class="reward__element_button regal-reward-state" on:click>
            {translateText('player1', 'Забрать награду')}
        </button>
    {:else if item.status === statusType.time}
        <div class="reward__element_button regal-reward-state time">
            {format("money", item.donate)} RC
        </div>
    {/if}
</div>