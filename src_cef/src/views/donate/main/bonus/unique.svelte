<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {packArt} from '../assets/store-art.js';
    import CaseSymbol from '../elements/roulette/case-symbol.svelte';
    import {translateText} from 'lang';
    import {accountUnique} from 'store/account';
    import {format} from 'api/formatter';
    import {executeClientAsync} from 'api/rage';
    import {onMount,onDestroy} from 'svelte';
    import {resolveOffer} from 'api/regal-store-offer.mjs';
    import {selectCase} from '../elements/roulette/state.js';
    let {SetView,SetPopup}=$props();
    let packages=$state(null),cases=$state(null),destroyed=false;
    let offer=$derived(resolveOffer($accountUnique,packages,cases));
    onMount(()=>{
        executeClientAsync('donate.getPack').then(raw=>{if(!destroyed&&typeof raw==='string'){const rows=JSON.parse(raw);packages=Array.isArray(rows)?rows:null;}}).catch(()=>{if(!destroyed)packages=null;});
        executeClientAsync('donate.roulette.getList').then(raw=>{if(!destroyed&&typeof raw==='string'){const data=JSON.parse(raw);cases=Array.isArray(data?.caseData)?data.caseData:null;}}).catch(()=>{if(!destroyed)cases=null;});
    });
    onDestroy(()=>{destroyed=true;});
    function onSelectMenu(){
        // Re-evaluate the live account state at click time; never use positions
        // in sparse catalogs or a previously consumed daily offer.
        const selected=resolveOffer($accountUnique,packages,cases);
        if(!selected)return;
        if(selected.category==='cases'){selectCase.set(selected.id);SetView('Roulette');}
        else SetPopup('PopupDpPopup',selected.item);
    }
</script>
{#if offer}
<div class="main-menu__header-element">
    <div class="main-menu__star-block">
        {#if offer.category==='cases'}<div class="star-img"><CaseSymbol image={offer.item.image}/></div>
        {:else}<div class="star-img" style="background-image:url({packArt(offer.id)})"></div>{/if}
    </div>
    <div class="main-menu__element-info">
        <div class="main-menu__timer-box"><div class="main-menu__timer box-center">{translateText('donate','Предложение дня')} (-30%)</div></div>
        <div class="main-menu__title">{offer.item.name}</div>
        {#if Array.isArray(offer.item.list)}<div class="main-menu__paragraph">{#each offer.item.list as line}<b>- </b>{line}<br />{/each}</div>
        {:else if offer.item.desc}<div class="main-menu__paragraph">{offer.item.desc}</div>{/if}
        <button type="button" class="newdonate__button_small" onclick={onSelectMenu}><span class="newdonate__button-text">{translateText('donate','Купить за')} <CurrencyIcon size="1em"/> {format('money',offer.price)} RC</span></button>
    </div>
</div>
{/if}
