<script>
    import {currencyDisplaySymbol} from 'api/regal-currency.mjs';
    import {format} from 'api/formatter';
    import {accountRedbucks} from 'store/account';
    import {charMoney} from 'store/chars';
    import {executeClient} from 'api/rage';
    import {platePrice} from './premium-prices.mjs';
    import {validPlateInput} from '../assets/store-presentation.mjs';
    import PurchaseDialog from './purchase-dialog.svelte';
    import NumberPhoto from '../assets/images/number.png';
    let number='',confirmed='',sent=false;
    $: valid=validPlateInput(number);
    $: quote=valid?platePrice(number):null;
    function onBuy(){
        if(!valid||sent||!quote||quote[0]<=0)return;
        if(quote[1]==='RB'?$accountRedbucks<quote[0]:$charMoney<quote[0]){window.notificationAdd(4,9,'Недостаточно средств!',3000);return;}
        const exact=number.toUpperCase();
        if(confirmed!==exact){confirmed=exact;return;}
        if(!window.loaderData.delay('donate.onBuy',1.5))return;
        sent=true;executeClient('client.donate.buyVehNumber',exact);
    }
</script>
<PurchaseDialog title="Номер для транспорта" illustration={NumberPhoto} on:mouseenter on:mouseleave>
    <p>От 1 до 8 букв латинского алфавита и цифр, без нуля в начале. Полученный номер будет доставлен на склад посылок.</p>
    <input aria-label="Номер для транспорта" maxlength="8" placeholder="REGAL" bind:value={number} disabled={sent} oninput={()=>{confirmed='';}}/>
    {#if quote}<p>{quote[2]}</p>{/if}
    <button class="regal-purchase-confirm" type="button" onclick={onBuy} disabled={!quote||sent}>{sent?'Запрос отправлен':quote?`${confirmed?'Подтвердить':'Купить за'} ${format('money',quote[0])} ${currencyDisplaySymbol(quote[1])}`:'Введите номер'}</button>
    {#if confirmed&&!sent}<button class="regal-purchase-cancel" type="button" onclick={()=>confirmed=''}>Отмена</button>{/if}
</PurchaseDialog>
