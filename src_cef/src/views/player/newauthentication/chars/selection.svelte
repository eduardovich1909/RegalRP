<script>
    import { selectChar, selectIndex } from './store.js';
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
<section class="regal-character-details" aria-label="Сведения о персонаже" class:regal-character-blocked={!canPlay} style:--slot-offset={Math.max(-1,Math.min(1,Number($selectIndex)-1))} onmouseenter={() => executeClient("client.camera.toggled",false)} onmouseleave={() => executeClient("client.camera.toggled",true)}>
    {#if $selectChar.ban}
        <div class="regal-auth-error">Персонаж заблокирован</div>
        {#if $selectChar.ban.Reason}<p class="regal-character-caption">Причина: {$selectChar.ban.Reason}<br/>Администратор: {$selectChar.ban.Admin}<br/>Дата блокировки: {$selectChar.ban.Time}<br/>До: {$selectChar.ban.Until}</p>{/if}
    {:else if data.DeleteData !== "-"}
        <p class="regal-auth-error">Отмените удаление персонажа, чтобы войти.</p>
    {/if}
    <button class="regal-auth-primary" type="button" disabled={!canPlay} onclick={onContinue}>Начать игру <span>→</span></button>
</section>

{/if}
