<script>
    import { selectIndex, selectType, settings } from './../store.js';
    export let charid;

    const onSelectSlot = () => {
        selectIndex.set (charid);
        selectType.set (settings.buy);
    }

</script>

<article class="regal-character-card" class:active={$selectIndex === charid}>
    <button type="button" class="regal-character-card-main" aria-pressed={$selectIndex === charid} aria-label={"Заблокированный слот " + (charid + 1)} onclick={onSelectSlot}>
        <div><small>СЛОТ {charid + 1}</small><strong>Заблокирован</strong><em>Дополнительный персонаж</em></div>
        <span class="regal-character-card-symbol auth-lock"></span>
    </button>
</article>
