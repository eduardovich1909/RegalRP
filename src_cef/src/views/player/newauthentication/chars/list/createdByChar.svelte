<script>
    import { experiencePercent } from 'api/progression.mjs';
    import { format } from 'api/formatter';
    import { selectChar, selectType, selectIndex, settings } from './../store.js';
    import { updateIndex } from 'store/customization';
    import moment from 'moment';
    import { setTime, elapsed } from 'api/moment';
    import { executeClient } from 'api/rage';
    export let charid;
    export let char;

    $: charData = char.Data;
    $: if ($selectIndex === charid && charData) {
        selectChar.set(char);
        setTime(charData.DeleteData !== "-" ? charData.DeleteData : false);
    }
    $: progress = Math.max(0,Math.min(100,Number(experiencePercent(charData.LVL,charData.EXP))||0));
    let isDell = false;
    const onSelectChar = () => {
        isDell=false;
        updateIndex(charid);
        selectIndex.set(charid);
        selectType.set(settings.char);
        selectChar.set(char);
    };
    const onDell = (event, cancel = false) => {
        event.stopPropagation();
        if ($selectIndex !== charid || charid > 2) return;
        if (isDell || cancel) {
            if (!window.loaderData.delay("delete",5)) return;
            isDell=false;
            executeClient("client.char.delete",charid);
        } else isDell=true;
    };
</script>

<article class="regal-character-card" class:active={$selectIndex === charid}>
    <button class="regal-character-card-main" type="button" aria-pressed={$selectIndex === charid} aria-label={charData.FirstName + " " + charData.LastName} onclick={onSelectChar}>
        <div>
            <small>Персонаж {charid + 1} · #{charData.UUID}</small>
            <strong>{charData.FirstName} {charData.LastName}</strong>
            <div class="regal-character-card-funds"><span>♧ $ {format("money",charData.Money)}</span><span>▣ $ {format("money",charData.BankMoney)}</span></div>
            <div class="regal-character-progress" aria-label={"Прогресс уровня " + Math.round(progress) + "%"}><span style={"width:"+progress+"%"}></span></div>
        </div>
        <div class="regal-character-level">{charData.LVL}<small>УРОВЕНЬ</small></div>
    </button>
    {#if $selectIndex === charid && charid <= 2}
        <div class="regal-character-card-detail regal-character-danger">
            {#if charData.DeleteData === "-"}
                <span>{isDell ? "Подтвердите удаление" : ""}</span>
                <button type="button" class="regal-character-delete" onclick={onDell}>{isDell ? "Подтвердить" : "Удалить"}</button>
            {:else}
                <span>Удаление через {moment.utc($elapsed).format("DD") - 1} д. {moment.utc($elapsed).format("HH")} ч.</span>
                <button type="button" class="regal-character-delete" onclick={e=>onDell(e,true)}>Отменить</button>
            {/if}
        </div>
    {/if}
</article>
