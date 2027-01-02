<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { executeClient } from 'api/rage';
    import { format } from 'api/formatter';
    import { accountRedbucks } from 'store/account';
    import { onMount, onDestroy } from 'svelte';
    import './main.scss';
    import bannerArt from './images/regal-sapper-banner.webp';
    import mineArt from './images/regal-sapper-mine.webp';

    export let onBack=null;
    const betMin=10, betMax=5000;
    const SlotListCoef=[1.1,1.2,1.4,1.6,2,2.5,3];
    let inputCash="10", round=null, IsGame=false, SelectSlot=-1, available=0;
    let SlotListToggled=Array.from({length:7},()=>Array(5).fill(false));
    let SlotToggled=Array(7).fill(-1);
    let pending=true, loaded=false, timer;
    function clearPending() { clearTimeout(timer);pending=false; }
    function send(event,...args) {
        if(pending)return;
        pending=true;
        timer=setTimeout(()=>{pending=false;window.notificationAdd(4,9,"Нет ответа сервера. Обновите состояние.",3000);},8000);
        executeClient(event,...args);
    }
    const errorText={
        active:"Раунд уже начат.", stake:"Недопустимая ставка или недостаточно RC.",
        stale:"Состояние раунда изменилось.", cell:"Выберите ячейку текущего ряда.",
        capacity:"На балансе недостаточно места для выплаты. Раунд сохранён."
    };
    function receiveState(json) {
        clearPending();
        let data;
        try {data=typeof json==='string'?JSON.parse(json):json;} catch{return;}
        if(!data)return;
        loaded=true;round=data.State;
        if(!round) {
            IsGame=false;SelectSlot=-1;available=0;
            SlotListToggled=Array.from({length:7},()=>Array(5).fill(false));
            SlotToggled=Array(7).fill(-1);
        } else {
            IsGame=!round.Settled;SelectSlot=IsGame?round.Progress:-1;
            available=round.Available;
            inputCash=String(round.Stake);
            SlotListToggled=Array.from({length:7},(_,r)=>
                Array.from({length:5},(_,c)=>r<round.Revealed.length?(c===round.Revealed[r]?9:true):false));
            SlotToggled=Array.from({length:7},(_,r)=>r===round.LostRow?false:r<round.Progress?true:-1);
            if(data.Applied && round.Settled) {
                window.notificationAdd(4,9,round.LostRow>=0?"К сожалению, вы проиграли.":`Выплата: ${format("money",round.Payout)} RC`,3000);
            }
        }
        if(data.Error && errorText[data.Error])window.notificationAdd(4,9,errorText[data.Error],3000);
    }
    function receiveError(message){clearPending();window.notificationAdd(4,9,message,4000);}
    const refresh=()=>send("client.sapper.view");
    onMount(()=>{
        window.events.addEvent("cef.sapper.state",receiveState);
        window.events.addEvent("cef.sapper.error",receiveError);
        pending=false;refresh();
    });
    onDestroy(()=>{
        clearTimeout(timer);
        window.events.removeEvent("cef.sapper.state",receiveState);
        window.events.removeEvent("cef.sapper.error",receiveError);
        // Closing the UI can only settle the verified current round.
        if(round&&!round.Settled)executeClient("client.sapper.cashout",round.Id);
    });
    const onSlotUse=(row,column)=>{
        if(IsGame && row===SelectSlot && !pending && round)send("client.sapper.pick",round.Id,row,column);
    };
    const onHandleInput=value=>inputCash=String(Math.min(betMax,Number(value.replace(/\D+/g,""))||0));
    const onStartGame=()=>{
        if(!loaded||IsGame||pending)return;
        const stake=Number(inputCash);
        if(!Number.isInteger(stake)||stake<betMin||stake>betMax||stake>Number($accountRedbucks)){
            window.notificationAdd(4,9,"Проверьте размер ставки и баланс.",3000);return;
        }
        send("client.sapper.bet",stake,round?round.Id:"");
    };
    const onGetWin=()=>{if(round&&IsGame&&!pending)send("client.sapper.cashout",round.Id);};
    const onExit=()=>{if(onBack)onBack();else window.router.setView("DonateMain");};
</script>

<main id="sapper" class:regal-sapper-standalone={!onBack}>
    <section class="regal-sapper-layout" aria-label="Сапёр">
        <header class="regal-sapper-header">
            <img class="regal-sapper-art" src={bannerArt} alt="" aria-hidden="true" />
            <div class="regal-sapper-heading">
                <span class="regal-sapper-emblem" aria-hidden="true">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><circle cx="11" cy="13" r="6"/><path d="m15 8 3-3m-1-2 1 2 3 1M11 4v3M4 6l2 2M2 13h3m13 0h3M5 19l2-2m4 2v3m6-4 2 2"/></svg>
                </span>
                <div>{#if !onBack}<p class="regal-sapper-kicker">МИНИ-ИГРЫ</p>{/if}<h1>Сапёр</h1><p class="regal-sapper-subtitle">Игровое поле · 7 рядов</p></div>
            </div>
            <button class="exit" type="button" on:click={onExit}>Выйти <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="m14 6-6 6 6 6"/></svg></button>
        </header>
        <div class="regal-sapper-columns">
            <section class="regal-sapper-board" aria-label="Игровое поле">
                <div class="regal-sapper-section-heading">
                    <div><h2>Игровое поле</h2><p>7 рядов · 5 ячеек</p></div>
                    <span class="regal-sapper-round">
                        {#if IsGame}Ряд {SelectSlot+1} из 7
                        {:else if loaded && round}Раунд завершён
                        {:else}Раунд не начат{/if}
                    </span>
                </div>
                <div class="regal-sapper-table-head" aria-hidden="true"><span>Коэфф.</span><span>Ячейки</span></div>
                <ol class="playZone">
                    {#each SlotListToggled as items, index}
                        <li class="group" class:current={SelectSlot===index&&IsGame}>
                            <span class="info" class:success={SlotToggled[index]===true} class:fail={SlotToggled[index]===false} class:half={SelectSlot===index}>{SlotListCoef[index]}×</span>
                            <ul class="items">
                                {#each items as slot, indexSlot}
                                    <li>
                                        <button type="button" class="regal-sapper-cell" class:checked={slot===false} class:success={slot===true} class:mine={slot===9}
                                            disabled={!IsGame || index!==SelectSlot || pending || !round}
                                            aria-label={`Ряд ${index+1}, ячейка ${indexSlot+1}${slot===9?', мина':slot===true?', без мины':', закрыта'}`}
                                            on:click={() => onSlotUse(index,indexSlot)}>
                                            {#if slot===9}
                                                <img class="regal-sapper-mine-art" src={mineArt} alt="" aria-hidden="true"/>
                                            {:else if slot===true}
                                                <svg class="regal-sapper-safe-art" viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M16 3 27 7v9c0 7-7 11-11 13C12 27 5 23 5 16V7l11-4Z" fill="rgba(104,175,130,.12)"/><path d="m10 16 4 4 8-8" stroke-width="2.2"/></svg>
                                            {:else}
                                                <svg class="regal-sapper-closed" viewBox="0 0 28 28" fill="none" stroke="currentColor" stroke-width="1.35" stroke-linejoin="round" aria-hidden="true"><path d="M14 3 25 14 14 25 3 14 14 3Z"/><path d="M14 9 19 14 14 19 9 14 14 9Z" fill="currentColor"/><path d="M1 7V1h6m14 0h6v6m0 14v6h-6m-14 0H1v-6" opacity=".5"/></svg>
                                            {/if}
                                        </button>
                                    </li>
                                {/each}
                            </ul>
                        </li>
                    {/each}
                </ol>
                <div class="regal-sapper-legend" aria-hidden="true">
                    <span><i></i> Закрытая</span><span><i class="safe"></i> Без мины</span><span><i class="bomb"></i> Мина</span>
                </div>
            </section>
            <aside class="regal-sapper-controls" aria-label="Раунд и баланс">
                <h2>Информация о раунде</h2>
                <div class="regal-sapper-data">
                    <span>Ваш баланс</span><strong><CurrencyIcon size="1em"/> {format("money",$accountRedbucks)} <small>RC</small></strong>
                </div>
                <div class="regal-sapper-data">
                    <span>{round&&round.Settled?'Выплата':'Доступно к получению'}</span>
                    <strong class="regal-sapper-win"><CurrencyIcon size="1em"/> {loaded?format("money",available):'—'} <small>RC</small></strong>
                </div>
                <div class="regal-sapper-status" role="status">
                    {#if pending}Ожидание ответа сервера…
                    {:else if !loaded}Состояние не загружено
                    {:else if IsGame}Выберите ячейку текущего ряда или завершите раунд.
                    {:else if round && round.LostRow>=0}Раунд завершён: проигрыш
                    {:else if round}Раунд завершён
                    {:else}Нет активного раунда{/if}
                </div>
                <div class="input">
                    <label for="regal-sapper-rate">Ставка, RC</label>
                    <input id="regal-sapper-rate" disabled={IsGame || pending || !loaded} class="rate" bind:value={inputCash} type="text" inputmode="numeric" on:input={(event) => onHandleInput(event.target.value,10)}>
                    <p class="regal-sapper-limits">От {betMin} до {format('money',betMax)} RC</p>
                    {#if pending}
                        <button class="btn" type="button" disabled>Ожидание…</button>
                    {:else if !loaded}
                        <button class="btn" type="button" on:click={refresh}>Обновить</button>
                    {:else if !IsGame}
                        <button class="btn" type="button" on:click={onStartGame}>Играть</button>
                    {:else}
                        <button class="btn" type="button" on:click={onGetWin}>Забрать</button>
                    {/if}
                </div>
                <p class="regal-sapper-note">Результат раунда и размер выплаты определяет сервер. Попадание на мину завершает раунд без выплаты.</p>
            </aside>
        </div>
    </section>
</main>
