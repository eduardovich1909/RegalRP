<script>
    import { selectChar } from './store.js';
    import { format } from 'api/formatter';
    import fraction from 'json/fraction.js';
    import { executeClient } from 'api/rage';
    export let onContinue;
    $: data = $selectChar?.Data;
    $: canPlay = data && !$selectChar.ban && data.DeleteData === "-" && Number.isInteger(data.UUID) && data.UUID > 0;
    let enterPressed=false;
    const onKeyDown = event => {
        if (!event.repeat && event.key === "Enter" && !(event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select"))) enterPressed=true;
    };
    const onKeyUp = (event) => {
        if (event.key !== "Enter") return;
        const armed=enterPressed;enterPressed=false;
        if (!armed || event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select")) return;
        if (canPlay) onContinue();
    };
</script>
<svelte:window onkeydown={onKeyDown} onkeyup={onKeyUp} onblur={()=>enterPressed=false}/>
{#if data}
<section class="regal-character-details" aria-label="Сведения о персонаже" onmouseenter={() => executeClient("client.camera.toggled",false)} onmouseleave={() => executeClient("client.camera.toggled",true)}>
    <div class="regal-auth-eyebrow">ВЫБРАННЫЙ ПЕРСОНАЖ</div>
    <h2>{data.FirstName} {data.LastName}</h2>
    <p class="regal-character-caption">#{data.UUID} · Уровень {data.LVL}</p>
    <div class="regal-character-stat-grid">
        <div><small>Наличные</small><strong>${format("money",data.Money)}</strong></div>
        <div><small>Банковский счёт</small><strong>${format("money",data.BankMoney)}</strong></div>
        <div class="wide"><small>Фракция</small><strong>{fraction[data.FractionID] || "Не состоит"}</strong></div>
    </div>
    {#if $selectChar.ban}
        <div class="regal-auth-error">Персонаж заблокирован</div>
        {#if $selectChar.ban.Reason}<p class="regal-character-caption">Причина: {$selectChar.ban.Reason}<br/>Администратор: {$selectChar.ban.Admin}<br/>Дата блокировки: {$selectChar.ban.Time}<br/>До: {$selectChar.ban.Until}</p>{/if}
    {:else if data.DeleteData !== "-"}
        <p class="regal-auth-error">Отмените удаление персонажа, чтобы войти.</p>
    {/if}
    <button class="regal-auth-primary" type="button" disabled={!canPlay} onclick={onContinue}>Начать игру <span>→</span></button>
</section>
<div class="regal-character-camera-hint"><span>Внешность персонажа</span><span>ENTER · выбор точки появления</span></div>
{/if}
