<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { translateText } from 'lang';
    import { onDestroy } from 'svelte';
    import {executeClient, executeClientAsync} from 'api/rage';
    import {selectCase} from './state.js';
    import {format} from 'api/formatter';
    import {accountRedbucks,accountUnique} from 'store/account';
    import {caseTotal} from 'api/regal-store-offer.mjs';
    import CaseSymbol from './case-symbol.svelte';
    import RewardCard from './reward-card.svelte';
    import './case-detail.css';

    export let SetView;
    const counts=[1,2,3,4,5,10,25,50,100];
    let caseData=null,requested=null,generation=0,destroyed=false,error=false;
    let currentCount=1,antiFlud=0;
    $: if($selectCase!==requested)loadCase($selectCase);
    $: exactPrice=caseData?caseTotal(caseData.price,caseData.index,currentCount,$accountUnique):null;

    async function loadCase(id){
        requested=id;const token=++generation;caseData=null;error=false;currentCount=1;
        try{
            const raw=await executeClientAsync("donate.roulette.getCase",id);
            if(destroyed||token!==generation)return;
            const next=typeof raw==='string'?JSON.parse(raw):null;
            if(!next||next.index!==id||!Number.isSafeInteger(next.price)||next.price<0||!Array.isArray(next.items)||typeof next.name!=='string')throw Error('case');
            caseData=next;
        }catch{if(!destroyed&&token===generation)error=true;}
    }
    onDestroy(()=>{destroyed=true;generation++;});

    function onOpen(){
        if(!caseData||exactPrice===null||antiFlud>Date.now())return;
        if($accountRedbucks<exactPrice)return window.notificationAdd(4,9,'Недостаточно Regal Coins!',3000);
        antiFlud=Date.now()+2500;
        executeClient("client.roullete.buy",caseData.index,currentCount);
    }
    function onCurrentCount(count){
        if(!caseData||caseTotal(caseData.price,caseData.index,count,$accountUnique)===null||antiFlud>Date.now())return;
        currentCount=count;
    }
</script>
{#if caseData}
    <div id="newdonate__roulette" class="regal-case-detail">
        <header class="regal-case-hero">
            <div class="regal-case-description">
                <button type="button" class="regal-case-back" aria-label="Назад к кейсам" onclick={()=>SetView("Cases")}><span aria-hidden="true">‹</span> Кейсы</button>
                <h2>{caseData.name}</h2>
                {#if caseData.desc}<p>{caseData.desc}</p>{/if}
                {#if caseData.price===0}<span class="regal-case-free">Бесплатный</span>{/if}
            </div>
            <div class="regal-case-cover">
                <CaseSymbol image={caseData.image}/>
            </div>
            {#if caseData.price>0}
                <section class="regal-case-purchase" aria-label="Покупка кейса">
                    <div class="regal-case-countgroup">
                        <h3>{translateText('donate','Количество кейсов')}</h3>
                        <div class="newdonate__roulette-count regal-case-quantities">
                            {#each counts as count}
                                <button type="button" class="newdonate__roulette-circle" class:active={currentCount===count} aria-pressed={currentCount===count} onclick={()=>onCurrentCount(count)}>{count}</button>
                            {/each}
                        </div>
                    </div>
                    <button type="button" class="newdonate__button_small regal-case-buy" disabled={exactPrice===null} onclick={onOpen}>
                        <span class="newdonate__button-text">{#if exactPrice!==null}<CurrencyIcon size="1.05em"/> {/if}{exactPrice===null?'Недоступно':`${translateText('donate','Купить за')} ${format('money',exactPrice)} RC`}</span>
                    </button>
                </section>
            {/if}
        </header>
        <div class="regal-case-opening">
            <button type="button" class="regal-case-open" onclick={()=>window.router.setPopUp("PopupRoulette",caseData.index)}>Открыть кейс</button>
        </div>
        <section class="regal-case-contents" aria-label="Содержимое кейса">
            <h3>Содержимое кейса <span>{caseData.items.length}</span></h3>
            <div class="newdonate__roulette-items regal-case-grid">
                {#each caseData.items as value,index}
                    <RewardCard {value} artId={caseData.index+'-'+index}/>
                {/each}
            </div>
            {#if !caseData.items.length}<p>Список наград недоступен.</p>{/if}
        </section>
    </div>
{:else if error}
    <div class="regal-case-unavailable" role="status">Не удалось получить содержимое кейса. <button type="button" onclick={()=>loadCase($selectCase)}>Повторить</button></div>
{/if}
