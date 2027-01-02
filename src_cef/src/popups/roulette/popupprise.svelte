<script>
    import {isCurrencyCaseReward,currencyRewardText} from 'api/regal-currency.mjs';
    import platinumCoin from '@/views/assets/brand/currency/platinum-coin.png';
    import {caseRewardVisual} from "@/views/donate/main/elements/roulette/case-reward-art.mjs";
    import VehicleTitle from "components/VehicleTitle.svelte";
    import { translateText } from 'lang'
    import { onDestroy } from 'svelte';
    export let SetPopup;
    export let popupData;
    import { format } from 'api/formatter'
    import {executeClient, executeClientAsync} from 'api/rage'

    let caseData = {};
    let isLoad = false;
    executeClientAsync("donate.roulette.getCaseOne").then((result) => {
        if (result && typeof result === "string") {
            caseData = JSON.parse(result);
            isLoad = true;
        }
    });

    let selectWin = 0;
    
    const round = () => popupData.find(item => item.winBlock?.RoundId)?.winBlock.RoundId;
    const pending = new Map();
    const Request = (sell, IndexList) => {
        const roundId = round();
        if (!roundId) return;
        const indices = IndexList === -1 ? popupData.filter(i => !i.Done && i.winBlock?.RoundId === roundId).map(i => i.winBlock.IndexList) : [IndexList];
        if (!indices.length || indices.some(i => pending.has(i))) return;
        indices.forEach(i => pending.set(i,setTimeout(() => pending.delete(i),5000)));
        executeClient("client.roullete.confirm", sell, IndexList, roundId);
    };
    const Take = (index, IndexList) => Request(false, IndexList);
    const Sell = (index, IndexList) => Request(true, IndexList);
    const Claimed = (roundId,index,ok) => {
        if (roundId !== round()) return;
        clearTimeout(pending.get(index)); pending.delete(index);
        if (ok !== true) return;
        const item = popupData.find(i => i.winBlock?.RoundId === roundId && i.winBlock.IndexList === index);
        if (!item) return;
        item.Done = true;
        popupData = [...popupData];
        ClosePopup();
    };
    window.events.addEvent("cef.roullete.claim", Claimed);
    onDestroy(() => { window.events.removeEvent("cef.roullete.claim", Claimed); pending.forEach(clearTimeout); pending.clear(); });

    const ClosePopup = () => {
        let isDone = true;
        
        popupData.forEach(item => {
            if (!item.Done && item.winBlock && caseData.items[item.winBlock.ItemIndex])
                isDone = false;
        });
        
        if (isDone)
            SetPopup ()
    }

    const onAllWinBlockPrice = (data) => {
        let price = 0;
        data.forEach(item => {
            if (!item.Done && item.winBlock && item.winBlock.Price)
                price += item.winBlock.Price;
        });
        return price;
    }
</script>

{#if isLoad}
{@const prizeArt=caseRewardVisual(caseData.items[popupData[selectWin].winBlock.ItemIndex])}
<div class="newdonate__prise">
    <div class="newdonate__prise-block" on:mouseenter on:mouseleave>
        <div class="newdonate__prise-title">{translateText('popups', 'Ты выбил из кейса')}</div>
        <div class="newdonate__prise-elements">
            {#each popupData as item, index}
                {#if !item.Done && item.winBlock && caseData.items[item.winBlock.ItemIndex]}
                <div class="newdonate__prise-main-element" on:mouseenter={() => selectWin = index}>
                    <div class="prise-main-buttons">
                        {#if item.winBlock.Price}
                            <div class="prise-main-button-img sell-item-img" tooltip={`Продать за: ${format("money", item.winBlock.Price)} RC`} on:click={() => Sell(index, item.winBlock.IndexList)}></div>
                        {/if}
                        <div class="prise-main-button-img take-item-img" tooltip="Оставить предмет" on:click={() => Take(index, item.winBlock.IndexList)}></div>
                    </div>
                    <div class="newdonate__prise-element {caseData.items[item.winBlock.ItemIndex].color}">
                        <div class="prise-img" style={`background-image: url(${isCurrencyCaseReward(caseData.items[item.winBlock.ItemIndex])?platinumCoin:document.cloud + `img/roulette/${caseData.items[item.winBlock.ItemIndex].image}.png`}`}></div>
                    </div>
                </div>
                {/if}
            {/each}
        </div>
        <div class="newdonate__prise-rarity">{#if prizeArt.isRL}<VehicleTitle name={prizeArt.title} isRL={true}/>{:else if prizeArt.kind==='rb'}{currencyRewardText(caseData.items[popupData[selectWin].winBlock.ItemIndex].title)}{:else}{@html caseData.items[popupData[selectWin].winBlock.ItemIndex].title}{/if}</div>
        <div class="newdonate__prise-name">{#if prizeArt.isRL}Купон на транспорт{:else}{@html prizeArt.kind==='rb'?currencyRewardText(popupData[selectWin].winBlock.Text):popupData[selectWin].winBlock.Text}{/if}</div>
        <div class="newdonate__prise-buttons">
            {#if onAllWinBlockPrice(popupData)}
            <div class="newdonate__button_small" on:click={() => Sell(0, -1)}>
                <div class="newdonate__button-text">{translateText('popups', 'Продать всё за')} {format("money", onAllWinBlockPrice(popupData))} RC</div>
            </div>
            {/if}
            <div class="newdonate__button_small yellow" on:click={() => Take(0, -1)}>
                <div class="newdonate__button-text">{translateText('popups', 'Забрать все')}</div>
            </div>
        </div>
    </div>
    <div class="newdonate__escape">
        <div class="box-flex">
            <span class="donateicons-esc"></span>
            <div class="newdonate__escape-title">ESC</div>
        </div>
        <div class="newdonate__escape-text">
            {translateText('popups', 'Нажми, чтобы закрыть')}
        </div>
    </div>
</div>
{/if}