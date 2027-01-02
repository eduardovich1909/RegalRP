<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { selectIndex, selectType, settings } from './../store.js';
    export let charid;

    const onSelectSlot = () => {
        selectIndex.set (charid);
        selectType.set (settings.buy);
    }

</script>

<article class="regal-character-card regal-character-free" class:active={$selectIndex === charid}>
    <button type="button" class="regal-character-card-main" aria-pressed={$selectIndex === charid} aria-label={"Заблокированный слот " + (charid + 1)} onclick={onSelectSlot}>
        <div><small>СЛОТ {charid + 1}</small><strong>Дополнительный слот</strong><em class="regal-slot-price"><CurrencyIcon size="1em"/> 500 RC</em></div>
        <span class="regal-character-card-symbol auth-lock"></span>
    </button>
</article>
