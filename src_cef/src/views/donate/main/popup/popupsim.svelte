<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {onMount,onDestroy} from 'svelte';
    import {format} from 'api/formatter';
    import {accountRedbucks} from 'store/account';
    import {charSim,charUUID} from 'store/chars';
    import {executeClient} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {simPrice} from './premium-prices.mjs';
    import {validSimInput} from '../assets/store-presentation.mjs';
    import PurchaseDialog from './purchase-dialog.svelte';
    import SimPhoto from '../assets/images/sim.png';
    export let embedded=false;
    let number='',confirmed='',sent=false,mounted=false,scopeActor=null,state='idle',serverQuote=null;
    const modal=(Date.now().toString(16).padStart(12,'0')+Math.floor(Math.random()*0xffffffffff).toString(16).padStart(10,'0')+Math.floor(Math.random()*0xffffffffff).toString(16).padStart(10,'0'));
    $: active=Number.isSafeInteger($charSim)&&$charSim>0;
    $: first=$charSim===-1;
    $: quote=first&&validSimInput(number)?simPrice(number):null;
    $: if(mounted&&embedded&&active&&!sent&&scopeActor===null&&Number.isSafeInteger($charUUID)&&$charUUID>0){
        scopeActor=$charUUID;executeClient('client.regal.simChange.modal',modal,scopeActor,true);
    }
    onMount(()=>{mounted=true;});
    onDestroy(()=>{if(scopeActor!==null)executeClient('client.regal.simChange.modal',modal,scopeActor,false);});
    addListernEvent('regal.simChange.state',raw=>{
        let data;try{data=JSON.parse(raw);}catch{return;}
        if(data?.modal!==modal||data.actor!==scopeActor||data.actor!==$charUUID)return;
        if(!['idle','loading','available','pending','applied','rejected','uncertain','unavailable','error','expired'].includes(data.state))return;
        if(data.state==='available'){
            if(Number(number)!==data.number||!Number.isSafeInteger(data.request)||data.request<=0||!Number.isSafeInteger(data.price)||data.price<=0)return;
            serverQuote={request:data.request,number:data.number,price:data.price};
        }else serverQuote=null;
        state=data.state;
    });
    function changeInput(){
        confirmed='';
        if(active&&scopeActor!==null){
            serverQuote=null;state='idle';executeClient('client.regal.simChange.cancel',modal,scopeActor);
        }
    }
    function onBuy(){
        if(!first||sent||!quote||quote[0]<=0||!validSimInput(number))return;
        if($accountRedbucks<quote[0]){window.notificationAdd(4,9,'Недостаточно Regal Coins!',3000);return;}
        if(confirmed!==number){confirmed=number;return;}
        if(!window.loaderData.delay('donate.onBuy',1.5))return;
        sent=true;executeClient('client.donate.buySim',Number(number));
    }
    function ask(){
        if(!active||scopeActor!==$charUUID||!/^[1-9][0-9]{0,6}$/.test(number)||['loading','pending','uncertain','applied'].includes(state))return;
        state='loading';serverQuote=null;executeClient('client.regal.simChange.quote',modal,scopeActor,number);
    }
    function confirmChange(){
        if(state!=='available'||!serverQuote||serverQuote.number!==Number(number)||scopeActor!==$charUUID)return;
        if($accountRedbucks<serverQuote.price){window.notificationAdd(4,9,'Недостаточно Regal Coins!',3000);return;}
        const exact=serverQuote;state='pending';serverQuote=null;
        executeClient('client.regal.simChange.confirm',modal,scopeActor,exact.request,exact.number);
    }
    function cancelChange(){serverQuote=null;state='idle';executeClient('client.regal.simChange.cancel',modal,scopeActor);}
</script>
<PurchaseDialog title={active&&!sent?'Смена номера телефона':'Номер для телефона'} illustration={SimPhoto} on:mouseenter on:mouseleave>
    {#if active&&sent}<p>SIM активирована. Номер: {$charSim}.</p>
    {:else if active&&embedded}
        <p>Текущий номер: {$charSim}. После смены прежний номер будет недоступен.</p>
        <input aria-label="Новый номер телефона" maxlength="7" inputmode="numeric" placeholder="1234567" bind:value={number}
            disabled={['pending','applied','uncertain'].includes(state)} oninput={changeInput}/>
        {#if state==='available'&&serverQuote}
            <p>Новый номер: {serverQuote.number}</p>
            <button type="button" class="regal-purchase-confirm" onclick={confirmChange}><CurrencyIcon size="1em"/> Подтвердить за {format('money',serverQuote.price)} RC</button>
            <button type="button" class="regal-purchase-cancel" onclick={cancelChange}>Отмена</button>
        {:else if state==='pending'}<p role="status">Ожидаем подтверждения сервера…</p>
        {:else if state==='applied'}<p role="status">Номер изменён.</p>
        {:else if state==='uncertain'}<p role="status">Результат оплаты неизвестен. Перезайдите и проверьте номер и баланс. Не повторяйте оплату.</p>
        {:else}
            {#if state==='unavailable'}<p role="status">Номер недоступен.</p>{:else if state==='error'}<p role="status">Не удалось получить стоимость.</p>{:else if state==='expired'}<p role="status">Срок предложения истёк.</p>{:else if state==='rejected'}<p role="status">Смена номера не выполнена.</p>{/if}
            <button class="regal-purchase-confirm" type="button" onclick={ask} disabled={state==='loading'||scopeActor!==$charUUID||!/^[1-9][0-9]{0,6}$/.test(number)}>{state==='loading'?'Проверяем номер…':'Проверить номер и стоимость'}</button>
        {/if}
    {:else if first}
        <p>Введите номер от 1 до 9 цифр без ведущего нуля.</p>
        <input aria-label="Номер для телефона" maxlength="9" inputmode="numeric" placeholder="420" bind:value={number} disabled={sent} oninput={changeInput}/>
        {#if quote}<p>{quote[2]}</p>{/if}
        <button class="regal-purchase-confirm" type="button" onclick={onBuy} disabled={!quote||sent}>{sent?'Запрос отправлен':quote?`${confirmed?'Подтвердить':'Купить за'} ${format('money',quote[0])} RC`:'Введите номер'}</button>
        {#if confirmed&&!sent}<button class="regal-purchase-cancel" type="button" onclick={()=>confirmed=''}>Отмена</button>{/if}
    {:else}<p>Номер телефона недоступен.</p>{/if}
</PurchaseDialog>
