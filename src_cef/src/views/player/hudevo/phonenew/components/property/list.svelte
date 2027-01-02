<script>
    import { currentPage } from '../../stores';
    import {propertyBridge} from "api/property-rage";
    const {executeClient, executeClientToGroup}=propertyBridge();
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import PropertyIcon from './icon.svelte';
    export let propertyList=[];
    export let onSelect;
    let filter='all';
    const tabs=[['all','Все'],['house','Дома'],['business','Бизнес']];
    $: visible=propertyList.filter(row=>filter==='all'||row.type===(filter==='house'?0:1));
    function setPoint(){executeClient('gps.name','Риэлторское агентство');executeClientToGroup('close');}
</script>
<div class="rp-filters" aria-label="Категории имущества">{#each tabs as [id,label]}<button type="button" data-keyboard-control class:active={filter===id} aria-pressed={filter===id} onclick={()=>filter=id} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>{label}</button>{/each}</div>
<div class="rp-list">
    {#each visible as item (`${item.type}:${item.id}`)}
        <button type="button" data-keyboard-control class="rp-item" onclick={()=>onSelect(item)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>
            <span class="rp-art"><PropertyIcon kind={item.type===0?'house':'business'}/></span>
            <span class="rp-copy"><strong>{item.type===0?'Дом':'Бизнес'} № {item.id}</strong><small>{item.isOwner?'Личный':'Подселённый'}</small></span><span class="rp-chevron" aria-hidden="true">›</span>
        </button>
    {:else}
        <div class="rp-empty" role="status">{propertyList.length?'В этой категории нет имущества':'Имущества нет'}</div>
        {#if !propertyList.length}<button type="button" data-keyboard-control class="rp-action" onclick={setPoint} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Риэлторское агентство</button><button type="button" data-keyboard-control class="rp-action" onclick={()=>currentPage.set('taxi')} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Вызвать такси</button>{/if}
    {/each}
</div>
