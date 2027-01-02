<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {executeClient, executeClientAsync} from 'api/rage'
	import News from './../news/index.svelte';
	import Chars from './chars.svelte';
	import Merger from './merger/index.svelte';
    import { isInput } from '@/views/player/newauthentication/store.js';
    import { accountRedbucks } from 'store/account'
    import { format } from 'api/formatter'
    import { selectType, settings } from './store.js';
    import '../regal-figma-entry.css';
	//import Registration from './registration/index.svelte';
    let PagesSorted = ["News", "Chars"];

    const Views = {
        News,
        Chars,
        Merger,
    }

    let SelectViews = "Chars";
    let spawnMode=false;


    let isMerger = true;

    const SetMerger = (toggled) => {
        isMerger = toggled;
    }

    const OnSelectViews = (view) => {
        if (!isMerger) 
            return;
        if ($isInput)
            return;
        if (SelectViews === view)
            return;
        
        SelectViews = view;
    }

    function onClickQ() {
        if (!isMerger) 
            return;
        let index = PagesSorted.findIndex (p => p === SelectViews)
        
        if(--index >= 0) {
            SelectViews = PagesSorted [index];
        }
    }

    function onClickE() {
        if (!isMerger) 
            return;
        let index = PagesSorted.findIndex (p => p === SelectViews)

        if (++index < PagesSorted.length) {
            SelectViews = PagesSorted [index];
        }
    }
    
    const onKeyUp = (event) => {
        if (!isMerger) 
            return;
        if ($isInput || event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement)
            return;
        const { keyCode } = event;
        
        if(keyCode == 81) {
            onClickQ ();
        } else if(keyCode == 69) { 
            onClickE ();
        }
    }

    const MouseUse = (toggled) => {
        executeClient ("client.camera.toggled", toggled);
    }

    let isMergerToggled = false;
    executeClientAsync("isMerger").then((result) => {
        isMergerToggled = result;
        if (isMergerToggled)
            PagesSorted = ["News", "Chars", "Merger"];
        else
            PagesSorted = ["News", "Chars"];
    });
</script>
<svelte:window onkeyup={onKeyUp} />

<div id="newauthentication" class="regal-characters" class:regal-editor-mode={SelectViews==="Chars" && $selectType===settings.create} class:regal-figma-spawn-mode={SelectViews==="Chars" && spawnMode}>
    {#if SelectViews==="Chars" && spawnMode}
    <header class="regal-figma-header"><div class="regal-figma-brand"><span class="regal-auth-wordmark"></span><span class="regal-figma-divider"></span><span>Лос-Сантос</span></div><div class="regal-figma-header-actions"><span class="regal-figma-header-button">RU</span></div></header>
    {:else}
    <header class="regal-auth-header">
        <div class="regal-auth-brand"><span class="regal-auth-wordmark"></span><span class="regal-auth-brand-divider"></span><span>ROLE PLAY</span></div>
        <nav class="regal-auth-nav" aria-label="Меню персонажей" onmouseenter={() => MouseUse(false)} onmouseleave={() => MouseUse(true)}>
            <button type="button" class="regal-key" disabled={!isMerger} onclick={onClickQ} aria-label="Предыдущий раздел">Q</button>
            {#each PagesSorted as page}
                <button type="button" disabled={!isMerger} class:active={SelectViews === page} aria-pressed={SelectViews === page} onclick={() => OnSelectViews(page)}>{({News:'Новости', Chars:'Персонажи', Merger:'Перенос персонажей'})[page]}</button>
            {/each}
            <button type="button" class="regal-key" disabled={!isMerger} onclick={onClickE} aria-label="Следующий раздел">E</button>
        </nav>
        <div class="regal-currency"><CurrencyIcon size="1.1em"/> {format("money", $accountRedbucks)} <small>RC</small></div>
    </header>
    {/if}
    <div class="newauthentification__characters">
        {#if SelectViews==="Chars"}<Chars onSpawnMode={value=>spawnMode=value}/>{:else}<svelte:component this={Views[SelectViews]} {SetMerger} {isMerger} />{/if}
    </div>
</div>
