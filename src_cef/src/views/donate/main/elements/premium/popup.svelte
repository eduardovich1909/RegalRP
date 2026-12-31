<script>
    import {premiumArt} from '../../assets/store-art.js';
    import { translateText } from 'lang'
    import { executeClient } from 'api/rage'
    export let popupData;
    export let SetPopup;
    import { accountRedbucks } from 'store/account'
    import {premiumPrice} from 'api/regal-store-offer.mjs';
    $: price=premiumPrice(popupData);

    const onBuy = () => {
        const exactPrice=premiumPrice(popupData);
        if(exactPrice===null)return;
        if($accountRedbucks<exactPrice)return window.notificationAdd(4,9,"Недостаточно Redbucks!",3000);
        const id=popupData?.id;
        if(!Number.isSafeInteger(id)||id<0)return;
        SetPopup ();
        executeClient ("client.donate.buy.premium", id);
    }

</script>

<div class="newdonate__special">
    <div class="newdonate__special-block" on:mouseenter on:mouseleave>
        <div class="newdonate__specialblock-left">
            <div class="newdonate__special-mainimg"></div>
            <div class="newdonate__special-sunduk h-premium" style="background-image: url({premiumArt(popupData.img)})"></div>
        </div>
        <div class="newdonate__special-info">
            <div class="newdonate__special-title">{popupData.name}</div>
            <div class="newdonate__special-gray">{translateText('donate', 'Что входит в набор')}?</div>
            <div class="newdonate__special-nabor">            
                {#each popupData.list as text, index}
                    <div class="newdonate__special-text"><b>- </b>{text}</div>
                {/each} 
            </div>
            <div class="newdonate__button_small" on:click={onBuy}>
                <div class="newdonate__button-text">{price===null?"Недоступно":`${translateText('donate', 'Купить за')} ${price} RB`}</div>
            </div>
        </div>
    </div>
    <div class="newdonate__escape">
        <div class="box-flex">
            <span class="donateicons-esc"></span>
            <div class="newdonate__escape-title">ESC</div>
        </div>
        <div class="newdonate__escape-text">
            {translateText('donate', 'Нажми, чтобы закрыть')}
        </div>
    </div>
</div>