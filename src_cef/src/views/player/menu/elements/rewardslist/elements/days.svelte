<script>
    import { translateText } from 'lang'
    import { daysName, getPngUrl, getTypeToTitle, statusType, getTimeFromMins } from './data'
    export let item;

</script>

<div class="reward__element" class:current={item.status===statusType.time || item.status===statusType.receive}>
    <div class="box-column">
        <div class="reward__element_title">{daysName [item.day]}</div>
        <div class="reward__element_subtitle">{item.desc}</div>
    </div>
    <div class="reward__element_box">
        <div class="reward__element_reward">
            <span class="tooltiptext">{getTypeToTitle (item.type, item.itemId)}</span>
            {#if item.type===3}<span class="regal-reward-currency">RB</span>{:else if item.type===2}<span class="regal-reward-currency">$</span>{:else}<div class="reward__element_img" style="background-image: url({getPngUrl (item)})"></div>{/if}
        </div>
    </div>

    {#if item.status === statusType.received}
        <div class="reward__element_button regal-reward-state taked">
            {translateText('player1', 'Получено')}
        </div>
    {:else if item.status === statusType.skip}
        <div class="reward__element_button regal-reward-state missed">
            {translateText('player1', 'Пропущено')}
        </div>
    {:else if item.status === statusType.receive}
        <button type="button" class="reward__element_button regal-reward-state" on:click>
            {translateText('player1', 'Забрать награду')}
        </button>
    {:else if item.status === statusType.time}
        <div class="reward__element_button regal-reward-state time">
            {getTimeFromMins (item.time)}
        </div>
    {:else}
        <div class="reward__element_button regal-reward-state upcoming">Ожидается</div>
    {/if}
</div>