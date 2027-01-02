<script>
    import {packArt} from '../../assets/store-art.js';
    import { translateText } from 'lang'
    import { format } from 'api/formatter'
    import { accountUnique } from 'store/account'
    import {offerPrice} from 'api/regal-store-offer.mjs';

    export let SetPopup;

    const onToServer = (item) => {
        if(offerPrice(item.price,"packages",item.id,$accountUnique)!==null)SetPopup ("PopupDpPopup", item);
    }

    let isLoad = false;

    import { executeClientAsync } from 'api/rage'

    let shopList = [];
    executeClientAsync("donate.getPack").then((result) => {
        if (result && typeof result === "string") {
            shopList = JSON.parse(result);

            isLoad = true;
        }
    });
</script>

{#if isLoad}
<div id="newdonate__donatelist">
    <div class="donatelist-elements">
        {#each shopList as item, index}
        <div class="donatelist-element">
            <div class="star-img" style="background-image: url({packArt(item.id)})"></div>
            <div class="donatelist-element__info">
                <div class="donatelist-element__title">{item.name}</div>
                <div class="donatelist-element__paragraph">{item.desc}</div>
                <div class="donatelist-element__button-box">
                    <div class="newdonate__button_small donatelist-element__button" on:click={() => onToServer (item)}>
                        <div class="newdonate__button-text">{offerPrice(item.price,"packages",item.id,$accountUnique)===null?"Недоступно":`${translateText('donate', 'Купить за')} ${format("money",offerPrice(item.price,"packages",item.id,$accountUnique))} RC`}</div>
                    </div>
                </div>
            </div>
        </div>
        {/each}
    </div>
</div>
{/if}