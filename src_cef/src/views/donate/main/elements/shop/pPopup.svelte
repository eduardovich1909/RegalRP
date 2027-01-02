<script>
    import {format} from 'api/formatter';
    import {executeClient} from 'api/rage';
    import {accountRedbucks} from 'store/account';
    import PurchaseDialog from '../../popup/purchase-dialog.svelte';
    export let popupData;
    export let SetPopup;
    let sent=false;
    $: price=Number.isSafeInteger(popupData?.price)&&popupData.price>0?popupData.price:null;
    function onBuy(){
        const id=popupData?.id,name=popupData?.isName||'';
        if(sent||price===null||!Number.isSafeInteger(id)||id<0||id>2||typeof name!=='string'||(id===0&&!name))return;
        if($accountRedbucks<price){window.notificationAdd(4,9,'Недостаточно Regal Coins!',3000);return;}
        sent=true;SetPopup();executeClient('client.donate.buy.char',id,name);
    }
</script>
<PurchaseDialog title={popupData?.name||'Услуга'} illustration={popupData?.img} on:mouseenter on:mouseleave>
    <p>{popupData?.text||''}</p>
    <button class="regal-purchase-confirm" type="button" disabled={price===null||sent} onclick={onBuy}>{price===null?'Недоступно':`Купить за ${format('money',price)} RC`}</button>
</PurchaseDialog>
