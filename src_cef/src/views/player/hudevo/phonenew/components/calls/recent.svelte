<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { executeClientToGroup, executeClientAsyncToGroup } from 'api/rage'
    import { TimeFormat } from 'api/moment'
    import { currentPage, selectNumber } from './../../stores'
    import { validate } from 'api/validation';

    export let updateView;

    let recents = [];
    let selectedRecent = null;

    executeClientAsyncToGroup("getRecents").then((result) => {
        if (result && typeof result === "string") {
            try{const parsed=JSON.parse(result);recents=Array.isArray(parsed)?parsed:[];}catch{recents=[];}
        }
    });

    const onCall = (number) => {

        number = Number (number);

        let check;

        check = validate("phonenumber", number);
        if(!check.valid) {
            window.notificationAdd(4, 9, check.text, 3000);
            return;
        }

        executeClientToGroup ("call", number)
        currentPage.set ("callView");
    }

    const onClear = () => {
        executeClientAsyncToGroup("recentsClear").then((result) => {
            if (result) {recents = [];selectedRecent=null;}
        });
    }

    const onInfo = (event, recent) => {
        event.stopPropagation();
        selectedRecent = recent;
    };
    const contact = () => {
        if(!selectedRecent)return;
        selectNumber.set(selectedRecent.Number);
        updateView("contacts");
    };
    const write = () => {
        if(!selectedRecent)return;
        selectNumber.set(selectedRecent.Number);
        currentPage.set("messages");
    };
    const isMissed = recent => recent.isCall===false && recent.duration===0;
    const callLabel = recent => isMissed(recent) ? 'Пропущенный' : recent.isCall ? 'Исходящий' : 'Входящий';
    const durationLabel = seconds => Number.isSafeInteger(seconds) && seconds>0
        ? (Math.floor(seconds/60)>0 ? Math.floor(seconds/60)+' мин. ' : '') + seconds%60+' сек.'
        : seconds===0 ? 'Без соединения' : '—';
    const initials = name => String(name??'').trim().split(/\s+/).slice(0,2).map(s=>s[0]??'').join('').toUpperCase() || '•';
    import { fade } from 'svelte/transition'    

</script>
<div class="newphone__contacts" in:fade>
    {#if selectedRecent}
        <section class="regal-recent-detail" aria-label="Информация о звонке">
            <div class="regal-recent-head">
                <button type="button" aria-label="Назад к недавним" onclick={()=>selectedRecent=null}>‹ Недавние</button>
                <button type="button" onclick={contact}>Контакт</button>
            </div>
            <div class="regal-recent-avatar" aria-hidden="true">{initials(selectedRecent.Name)}</div>
            <h2>{selectedRecent.Name||selectedRecent.Number}</h2>
            <div class="regal-recent-number">{selectedRecent.Number}</div>
            <div class="regal-recent-actions">
                <button type="button" onclick={write}>Написать</button>
                <button type="button" onclick={()=>onCall(selectedRecent.Number)}>Позвонить</button>
            </div>
            <article class="regal-recent-log">
                <b class:missed={isMissed(selectedRecent)}>{callLabel(selectedRecent)}</b>
                <span>{TimeFormat(selectedRecent.time,"DD.MM.YYYY HH:mm")}</span>
                <small>{durationLabel(selectedRecent.duration)}</small>
            </article>
        </section>
    {:else}
    <div class="box-center box-between w-1 newphone__project_padding16">
        <div class="newphone__maps_header">{translateText('player2', 'Недавние')}</div>
        <div class="blue" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onClear}>{translateText('player2', 'Очистить')}</div>
    </div>
    {#if recents && recents.length > 0}
        <div class="newphone__contacts_list big">
            {#each recents as recent}
                <div class="newphone__recent_element">
                    <div class="newphone__recent_call" role="button" tabindex="0" data-keyboard-control aria-label={"Позвонить: " + recent.Name} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => onCall (recent.Number)}>
                        <div class="box-flex">
                            <div class="phoneicons-call" style="opacity: {recent.isCall ? 1 : 0}"></div>
                            <div class="newphone__recent_name" class:regal-recent-missed={isMissed(recent)}>{recent.Name}</div>
                        </div>
                        <div class="gray">{TimeFormat (recent.time, "H:mm")}</div>
                    </div>
                    <div class="newphone__recent_info" role="button" tabindex="0" data-keyboard-control aria-label={"Информация: " + recent.Name} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={(e) => onInfo (e, recent)}>
                        <div class="phoneicons-info"></div>
                    </div>
                </div>
            {/each}
        </div>
    {:else}
        <div class="contactgray newphone__project_padding16">{translateText('player2', 'История звонков была очищена или с данной сим-карты ещё не было звонков. Пора совершить первый!')}</div>
    {/if}
    {/if}
</div>