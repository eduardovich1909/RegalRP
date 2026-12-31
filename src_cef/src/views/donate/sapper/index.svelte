<script>
    import { translateText } from 'lang';
    import { executeClient } from 'api/rage';
    import { format } from 'api/formatter';
    import { accountRedbucks } from 'store/account';
    import { onMount, onDestroy } from 'svelte';
    import './main.scss';
    import logo from './images/logo-sapper.png';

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
        active:"Раунд уже начат.", stake:"Недопустимая ставка или недостаточно RB.",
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
                window.notificationAdd(4,9,round.LostRow>=0?"К сожалению, вы проиграли.":`Выплата: ${format("money",round.Payout)} RB`,3000);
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

<div id="sapper">
    <div class="game">
        <div class="box">

            <div class="content">
                <img src={logo} alt="" class="logoSapper" />

                <div class="title">{translateText('donate', 'Игра')} -<span>{translateText('donate', 'Сапёр')}</span></div>
                <p class="desc">{translateText('donate', 'Игра "Сапёр" - проверьте свою удачу, с каждым шагом двигаясь ко всё более крупному призу')}!</p>
                <div class="title rb">{translateText('donate', 'Ваш баланс')}: <span>{format("money", $accountRedbucks)} RB</span></div>
                

                <div class="win">
                    <div class="n">{format("money", available)} RB</div>
                    <p>{translateText('donate', 'твой выигрыш')}</p>
                </div>

                <ul class="playZone">

                    {#each SlotListToggled as items, index}
                        <li class="group">
                            <div class="info" class:success={SlotToggled[index] === true} class:fail={SlotToggled[index] === false} class:half={SelectSlot === index}>
                                {SlotListCoef [index]}X
                            </div>
                            <ul class="items">
                                {#each items as slot, indexSlot}
                                    <li class:checked={slot === false}
                                        class:success={slot === true}
                                        class:mine={slot === 9} 
                                        on:click={() => onSlotUse (index, indexSlot)}></li>
                                {/each}
                            </ul>
                        </li>
                    {/each}             
                </ul>
                <div class="input">
                    <input disabled={IsGame || pending || !loaded} class="rate" bind:value={inputCash} type="text" on:input={(event) => onHandleInput (event.target.value, 10)}>

                    {#if pending}
                    <div class="btn">Ожидание…</div>
                    {:else if !loaded}
                    <div class="btn" on:click={refresh}>Обновить</div>
                    {:else if !IsGame}
                    <div class="btn" on:click={onStartGame}>{translateText('donate', 'Играть')}</div>
                    {:else}
                    <div class="btn" on:click={onGetWin}>{translateText('donate', 'Забрать')}</div>
                    {/if}
                    <div class="exit" on:click={onExit}>{translateText('donate', 'Выйти')}</div>
                </div>
            </div>

        </div>
    </div>
</div>