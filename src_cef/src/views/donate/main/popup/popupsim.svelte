<script>
    import {format} from 'api/formatter';
    import {accountRedbucks} from 'store/account';
    import {charSim} from 'store/chars';
    import {executeClient} from 'api/rage';
    import {simPrice} from './premium-prices.mjs';
    import {validSimInput} from '../assets/store-presentation.mjs';
    import PurchaseDialog from './purchase-dialog.svelte';
    import SimPhoto from '../assets/images/sim.png';
    let number='',confirmed='',sent=false;
    $: active=Number.isSafeInteger($charSim)&&$charSim>0;
    $: quote=!active&&validSimInput(number)?simPrice(number):null;
    function onBuy(){
        if(active||sent||!quote||quote[0]<=0||!validSimInput(number))return;
        if($accountRedbucks<quote[0]){window.notificationAdd(4,9,'Недостаточно Redbucks!',3000);return;}
        if(confirmed!==number){confirmed=number;return;}
        if(!window.loaderData.delay('donate.onBuy',1.5))return;
        sent=true;executeClient('client.donate.buySim',Number(number));
    }
</script>
<PurchaseDialog title="Номер для телефона" illustration={SimPhoto} on:mouseenter on:mouseleave>
    {#if active}<p>У вас уже есть активная SIM. Смена номера недоступна до обновления сервера.</p>
    {:else}
        <p>Введите номер от 1 до 9 цифр без ведущего нуля.</p>
        <input aria-label="Номер для телефона" maxlength="9" inputmode="numeric" placeholder="420" bind:value={number} disabled={sent} on:input={()=>{confirmed='';}}/>
        {#if quote}<p>{quote[2]}</p>{/if}
        <button class="regal-purchase-confirm" type="button" onclick={onBuy} disabled={!quote||sent}>{sent?'Запрос отправлен':quote?`${confirmed?'Подтвердить':'Купить за'} ${format('money',quote[0])} RB`:'Введите номер'}</button>
        {#if confirmed&&!sent}<button class="regal-purchase-cancel" type="button" onclick={()=>confirmed=''}>Отмена</button>{/if}
    {/if}
</PurchaseDialog>
