<script>
    import './main.sass'
    import { executeClient } from 'api/rage'
    import { fly } from 'svelte/transition';
    import { translateText } from 'lang'
    import { format } from 'api/formatter';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    export let popupData;

    let title = popupData.title,
        text = popupData.text;
    const candidate=popupData.houseSale;
    const sale=candidate&&Number.isSafeInteger(candidate.id)&&candidate.id>=0&&Number.isSafeInteger(candidate.amount)&&candidate.amount>=0?candidate:null;
    let sent=false;
    function respond(state){
        if(sent)return;
        sent=true;executeClient('client:OnDialogCallback',state);
    }
    const HandleKeyDown = (event) => {
        if(event.keyCode===27)respond(false);
        else if(event.keyCode===13&&(!sale||!event.target?.closest?.('button')))respond(true);
    }
</script>

<svelte:window onkeyup={HandleKeyDown} />
{#if sale}
    <div class="regal-house-sale-scrim" role="dialog" aria-modal="true" aria-label="Продажа недвижимости">
        <div class="regal-house-sale-card">
            <h2>Продажа недвижимости</h2>
            <p class="regal-house-sale-id">Дом №{sale.id}</p>
            <div class="regal-house-sale-quote"><span>Сумма выплаты</span><strong>$ {format('money',sale.amount)}</strong></div>
            <p class="regal-house-sale-copy">Подтвердите продажу государству.</p>
            <div class="regal-house-sale-buttons">
                <button type="button" disabled={sent} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>respond(false)}>Отмена</button>
                <button type="button" disabled={sent} data-keyboard-control class="destructive" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>respond(true)}>Продать</button>
            </div>
        </div>
    </div>
{:else}
<div class="popup__newhud">
    <div class="popup__newhud_box">
        {#if title.length > 0}
        <div class="popup__newhud_title">
            <span class="hud__icon-info popup__newhud_icon"></span> {title}
        </div>
        {/if}

        {#if text.length > 0}
            <div class="popup__newhud_text">{@html text}</div>
        {/if}
        <div class="popup__newhud__buttons">
            <div class="popup__newhud_button" in:fly={{ y: 50, duration: 350 }} onclick={()=>respond(true)}>{translateText('popups', 'Подтвердить')}</div>
            <div class="popup__newhud_button" in:fly={{ y: 50, duration: 750 }} onclick={()=>respond(false)}>{translateText('popups', 'Отмена')}</div>
        </div>
    </div>
</div>
{/if}
