<script>
    import { translateText } from 'lang'
    import './main.sass';
    import './regal.css';

    import Everyday from './everyday.svelte'
    import Donates from './donates.svelte'

    const Views = {
        Everyday,
        Donates
    }

    let selectView = "Everyday";
    let isLoad = false;

    const onSelectView = (view) => {
        if (isLoad)
            return;

        selectView = view;
    }
    const onSetLoad = (toggled) => {
        isLoad = toggled;
    }
</script>

<div id ="rewardslist" class="regal-reward-layout">
    <div class="rewardslist__nav regal-reward-tabs">
        
        <button type="button" class="rewardslist__subtitle" class:active={selectView === "Everyday"} on:click={() => onSelectView ("Everyday")}>{translateText('player1', 'Ежедневные награды')}</button>
        <button type="button" class="rewardslist__subtitle" class:active={selectView === "Donates"} on:click={() => onSelectView ("Donates")}>{translateText('player1', 'Бонусы за пополнение')}</button>
    </div>
    <svelte:component this={Views[selectView]} {onSetLoad} />
    
</div>