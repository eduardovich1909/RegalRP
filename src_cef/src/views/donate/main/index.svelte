<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { translateText } from 'lang'
    import './assets/main.sass';
    import './assets/regal-f2-store.css';
    import {onMount,onDestroy} from 'svelte';
    import {charUUID} from 'store/chars';
    import Unique from './bonus/unique.svelte';
    import Sapper from '../sapper/index.svelte';
    import ImgShop from './assets/images/menu/shop.png';
    import ImgPackages from './assets/images/menu/packages.png';
    import {caseArt} from './assets/store-art.js';
    import ImgPremium from './assets/images/menu/premium.png';
    export let embedded=false;
    export let section="MainMenu";
    export let revision=0;
    export let onSection=()=>{};
    export let onPopup=()=>{};
    let lastRevision=-1;
	import { fade } from 'svelte/transition';
    import { accountRedbucks } from 'store/account'
    import { serverDateTime, serverDonatMultiplier } from 'store/server'
    import { format } from 'api/formatter'
    import { executeClient } from 'api/rage'
    import { TimeFormat } from 'api/moment'
    import MainMenu from './mainmenu.svelte';
    import Shop from './elements/shop/index.svelte';
    import Personal from './elements/personal/index.svelte';

    import Roulette from './elements/roulette/index.svelte';
    import Cases from './elements/roulette/list.svelte';

    import Premium from './elements/premium/index.svelte';

    let Views = {
        MainMenu,
        Shop,
        Personal,
        Roulette,
        Cases,
        Premium,
        Sapper,
    }
    let SelectView = "MainMenu";

    const SetView = (view) => {
        if(!Object.prototype.hasOwnProperty.call(Views,view))return;
        if(embedded)SetPopup();
        SelectView = view;
        if(embedded)onSection(view==='Roulette'?'Cases':view);
    }
    const tabs=[{id:"MainMenu",label:"Обзор"},{id:"Shop",label:"Услуги",image:ImgShop},{id:"Personal",label:"Наборы",image:ImgPackages},{id:"Cases",label:"Кейсы",image:caseArt('',250)},{id:"Premium",label:"Подписки и VIP",image:ImgPremium}];
    $: if(embedded&&lastRevision!==revision){lastRevision=revision;SetView(section);}

    import PopupChange from './popup/popupchange.svelte';
    import PopupPremium from './elements/premium/popup.svelte';
    import PopupPayment from './popup/popuppayment.svelte';
    import PopupDpPopup from './elements/personal/dpPopup.svelte';
    import PopupPPopup from './elements/shop/pPopup.svelte';
    import PopupCPopup from './elements/shop/cPopup.svelte';
    import PopupNomer from './popup/popupnomer.svelte';
    import PopupSim from './popup/popupsim.svelte';
    import PopupInfo from './popup/popupinfo.svelte';

    let Popups = {
        PopupChange,
        PopupPremium,
        PopupDpPopup,
        PopupPPopup,
        PopupInfo,
        PopupSim,
        PopupPayment,
        PopupCPopup,
        PopupNomer
    }

    let SelectPopup = "";
    let SelectPopupData = null;
    let AreaPopup = false;

    const SetPopup = (popup = null, data = null) => {
        if (popup === -1 && AreaPopup)
            return;
        // Keep the selected data alive until the closing transition finishes.
        // A new popup always replaces it; onBuy snapshots args before close.
        AreaPopup=false;
        if(Popups[popup])SelectPopupData = data;
        SelectPopup = popup;
        if(embedded){const open=Boolean(Popups[popup]);onPopup(open);executeClient("client.donate.f2.popup",open);}
    }

    const HandleKeyDown = (event) => {
        const { keyCode } = event;
        if (embedded || keyCode !== 27) return;
        if (Popups[SelectPopup]) {
            SetPopup();
        } else {
            if (SelectView === "MainMenu") {
                executeClient ("client.donate.close");
            }
            else SelectView = "MainMenu";
        }
    }

    let isLoad=false, loadState='loading', expectedActor=null, mounted=false, destroyed=false, timer, catalogRevision=0;
    function load(actor=$charUUID){
        clearTimeout(timer);isLoad=false;loadState='loading';expectedActor=actor;
        if(embedded){
            if(!Number.isSafeInteger(actor)||actor<=0){loadState='error';return;}
            executeClient('client.donate.f2.load',actor);
        }else executeClient('client.donate.load');
        timer=setTimeout(()=>{if(!destroyed&&!isLoad)loadState='error';},10000);
    }
    function result(state,actor,revision=0){
        if(!embedded||destroyed||actor!==expectedActor||actor!==$charUUID)return;
        if(!Number.isSafeInteger(revision)||revision<0||!['ready','error'].includes(state))return;
        clearTimeout(timer);
        if(catalogRevision!==revision||state!=='ready'){SetPopup();catalogRevision=revision;}
        isLoad=state==='ready';loadState=isLoad?'ready':'error';
    }
    $: if(embedded&&mounted&&expectedActor!==$charUUID){SetPopup();SelectView='MainMenu';onSection('MainMenu');executeClient('client.donate.f2.cancel');load($charUUID);}
    import { addListernEvent } from 'api/functions';
    addListernEvent('donate.init',()=>{if(!embedded&&!destroyed){clearTimeout(timer);isLoad=true;loadState='ready';}});
    addListernEvent('donate.error',()=>{if(!embedded&&!destroyed){clearTimeout(timer);isLoad=false;loadState='error';}});
    addListernEvent('donate.f2.result',result);
    addListernEvent('donate.f2.escape',()=>{if(embedded)SetPopup();});
    onMount(()=>{mounted=true;load();});
    onDestroy(()=>{destroyed=true;clearTimeout(timer);if(embedded){onPopup(false);executeClient('client.donate.f2.cancel');}});
</script>

<svelte:window onkeyup={HandleKeyDown} />

<div class={embedded?"regal-f2-store":"regal-standalone-store"} ondragstart={e=>{if(e.target instanceof HTMLImageElement)e.preventDefault()}}>
{#if isLoad && (!embedded || expectedActor===$charUUID)}
    {#key catalogRevision}
    {#if Popups[SelectPopup]}
    <div id="newdonate__popup" class={Popups[SelectPopup]?"active":""} onclick={() => SetPopup (-1)} in:fade={{duration: 250}} out:fade={{duration: 200}}>
        {#if embedded}<button class="regal-store-popup-close" type="button" aria-label="Закрыть окно магазина" onclick={()=>SetPopup()}>ESC ×</button>{/if}
        {#if SelectPopup==="PopupSim"}
        <PopupSim {embedded} on:mouseenter={e=>AreaPopup=true} on:mouseleave={e=>AreaPopup=false}/>
        {:else}<svelte:component this={Popups[SelectPopup]} {SetPopup} popupData={SelectPopupData} on:mouseenter={e => AreaPopup = true} on:mouseleave={e => AreaPopup = false} />{/if}
    </div>
    {/if}

    <div id="newdonate" class={Popups[SelectPopup]?"popupOpened":""}>
        {#if embedded}
          <div class="regal-store-top"><button type="button" class="regal-store-balance" onclick={()=>SetPopup("PopupInfo")} aria-label="Баланс Regal Coins"><CurrencyIcon size="1.15em"/> {format("money",$accountRedbucks)} RC</button></div>
        {:else}
        <div class="box-date">
            <div class="box-time">
                <div class="time">{TimeFormat ($serverDateTime, "H:mm")}</div>
                {TimeFormat ($serverDateTime, "DD.MM.YYYY")}
            </div>
        </div>
        <div class="newdonate__header">
            <div class="newdonate__header-left">
                <div class="header__title-block">
                    <div class="shop-img"></div>
                    <div class="newdonate__title">{translateText('donate', 'Донат-меню')}</div>
                    <div class={"back-button"+(SelectView!=="MainMenu"?" active":"")} onclick={() => SetView("MainMenu")}>
                        <span class="back-img"></span>
                        <div>{translateText('donate', 'Назад')}</div>
                    </div>
                </div>
                <div class="newdonate__subtitle">
                    {translateText('donate', 'Добро пожаловать! На этой странице представлены к приобретению за')}<b>RC</b>:{translateText('donate', 'кейсы, подписки, VIP-статусы, донат-пакеты, редкие вещи, смена имени/внешности, конвертация валюты и другие интересности')};
                </div>
            </div>
            <div class="newdonate__header-right">
                <div class="newdonate__header-coins">
                    <div class="newdonate__header-coin" onclick={() => SelectPopup = "PopupInfo" }>
                        <div class="header-coin__top">
                            <div class="newdonate__coin redbucks"></div>
                            <div class="newdonate__count">{format("money", $accountRedbucks)}</div>
                        </div>
                        <div class="newdonate__header-info">{translateText('donate', 'Подробнее')}</div>
                    </div>
                    <!--<div class="newdonate__header-coin">
                        <div class="header-coin__top">
                            <div class="newdonate__coin bitcoin"/>
                            <div class="newdonate__count">0</div>
                        </div>
                        <div class="newdonate__header-info" onclick={() => SelectPopup = "PopupPrise" }>Подробнее</div>
                    </div>-->
                </div>
               <div class="newdonate__button">
                    <div class="newdonate__button-main">
                        <div class="newdonate__button-text">Пополнение RC</div>
                        {#if $serverDonatMultiplier > 1}<div class="newdonate__button-x2">x{$serverDonatMultiplier}</div>{/if}
                    </div>
                </div>
            </div>
        </div>
        {/if}
        {#if embedded && SelectView==='MainMenu'}
            <div class="regal-store-overview"><div class="regal-store-tiles">{#each tabs.filter(t=>t.image) as tab}<button type="button" onclick={()=>SetView(tab.id)}><img src={tab.image} alt=""/><strong>{tab.label}</strong></button>{/each}</div><div class="regal-store-unique"><Unique {SetView} {SetPopup}/></div></div>
        {:else if SelectView==='Sapper'}<Sapper onBack={()=>SetView('Shop')}/>
        {:else if SelectView==='Shop'}<Shop {SetPopup}/>
        {:else}<svelte:component this={Views[SelectView]} {SetView} {SetPopup} isPopup={Popups[SelectPopup]} />{/if}
    </div>
    {/key}
{:else if embedded || loadState==='error'}
    <div class="regal-store-loading" role="status"><strong>{loadState==='error'?'Не удалось загрузить магазин':'Магазин пока недоступен'}</strong><button type="button" onclick={()=>load()}>Повторить</button></div>
{/if}
</div>