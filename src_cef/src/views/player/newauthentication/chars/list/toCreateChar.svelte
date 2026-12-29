<script>
    export let charid;
    import { selectIndex, selectType, settings, selectChar } from './../store.js';
    import { updateIndex } from 'store/customization';
    const onSelectChar=()=>{
        updateIndex(charid);
        selectChar.set(false);
        selectIndex.set(charid);
        selectType.set(settings.create);
    };
</script>

<article class="regal-character-card regal-character-free" class:active={$selectIndex === charid}>
    <button type="button" class="regal-character-card-main" aria-pressed={$selectIndex === charid} aria-label={"Создать персонажа, слот " + (charid + 1)} onclick={onSelectChar}>
        <div><small>СЛОТ {charid + 1}</small><strong>Свободный слот</strong><em>Создать персонажа</em></div>
        <span class="regal-character-card-symbol">+</span>
    </button>
</article>
