<script>
    import './main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';

    import { getQuest, getActors } from 'json/quests/quests.js';
	import { fade } from 'svelte/transition';
    import { tick, untrack } from 'svelte';
    import { executeClient } from 'api/rage';
    import Achivment from '@/views/quests/achivment/index.svelte';   
    
    let { viewData } = $props();

    const volumeSound = 0.25;

    let questData = $state({
        actorName: 0,
        data: 0,
        select: 0
    });

    let selectTitleData = $state(0);
    let titleData = $state([]);
    
    let QuestCompilityData = $state(false);

    let messageRegion = $state();
    let answersRegion = $state();

    // Only the latest single displayed utterance accepts current answers.
    let atCurrentMessage = $derived(selectTitleData === titleData.length - 1);

    const selectAnswer = async (step) => {
        const buttons = questData.data && questData.data.buttons;
        if (!atCurrentMessage || !Array.isArray(buttons) || !buttons.length) return;
        questData.select = (questData.select + step + buttons.length) % buttons.length;
        await tick();
        const button = answersRegion && answersRegion.querySelectorAll('button')[questData.select];
        if (button) button.focus();
    };

    const handleArrowKeys = (event) => {
        if (!questData.data && !QuestCompilityData) return;
        const key = event.key;
        if (key === 'Escape') {
            event.preventDefault();
            handleEsc();
        } else if (key === 'ArrowLeft' || key === 'ArrowUp') {
            event.preventDefault();
            selectAnswer(-1);
        } else if (key === 'ArrowRight' || key === 'ArrowDown') {
            event.preventDefault();
            selectAnswer(1);
        } else if (key === 'Enter') {
            // A focused native button already dispatches a click on Enter.
            // Never dispatch the quest again from the window handler.
            if (event.target instanceof Element && event.target.closest('button') && !QuestCompilityData) return;
            event.preventDefault();
            if (questData.data && !atCurrentMessage) {
                goCurrent();
            } else {
                handleEnter();
            }
        }
    };

    // getQuest returns the shared JSON object. Never overwrite that source
    // when constructing error/success variants of the dialogue.
    const readQuest = (actor, id) => ({ ...getQuest(actor, id) });

    const handleEsc = () => {
        if (QuestCompilityData) {
            clearData ();
            executeClient("client.quest.perform", true);
        } else if (questData && questData.data) {
            clearData ();
            executeClient("client.quest.close");
        }
    }

    const handleEnter = () => {
        if (questData.data && questData.data.buttons && questData.data.buttons.length && questData.data.buttons[questData.select] !== undefined)
            clickButton (questData.data.buttons[questData.select]);
        else if (QuestCompilityData && QuestCompilityData.actorName) { 
            if (QuestCompilityData.selectId) {           
                questData.select = 0;
                questData.actorName = QuestCompilityData.actorName;
                questData.data = readQuest(QuestCompilityData.actorName, QuestCompilityData.selectId);

                if (questData.data.sound) 
                    executeClient ("sounds.playQuest", questData.data.sound, volumeSound);

                titleData = [
                    ...titleData,
                    questData.data.text
                ];
                selectTitleData = titleData.length - 1;
                resetScroll();
                QuestCompilityData = false;
                executeClient("client.quest.perform", false);
            } else {
                QuestCompilityData = false;
                executeClient("client.quest.perform", true);
            }
        }
    }

    /////////////////////////////////
    const clickButton = (item) => {
        if (!item || !questData.data || !atCurrentMessage) return;
        if (item.questId) {
            if (item.type === "perform") { //Сначала открываем диалог с наградой
                if (questData.data.Reward) {
                    QuestCompilityData = {
                        actorName: questData.actorName,
                        selectId: item.questId,
                        Desc: questData.data.Desc,
                        Reward: questData.data.Reward
                    };
                    clearData (false);
                } else {
                    executeClient("client.quest.perform", false);

                    questData.select = 0;
                    questData.data = readQuest(questData.actorName, item.questId);

                    if (questData.data.sound) 
                        executeClient ("sounds.playQuest", questData.data.sound, volumeSound);

                    titleData = [
                        ...titleData,
                        questData.data.text
                    ];
                    selectTitleData = titleData.length - 1;
                resetScroll();
                }
            } else {
                if (item.type === "action") 
                    executeClient("client.quest.action", false);
                    
                questData.select = 0;
                questData.data = readQuest(questData.actorName, item.questId);
                    
                if (questData.data.sound) 
                    executeClient ("sounds.playQuest", questData.data.sound, volumeSound);

                titleData = [
                    ...titleData,
                    questData.data.text
                ];
                selectTitleData = titleData.length - 1;
                resetScroll();
            }
        } else if (item.type === "take") {
            clearData ();
            if (item.index != undefined) 
                executeClient("client.quest.take", item.index);
            else
                executeClient("client.quest.take", 0); 
        } else if (item.type === "action") {
            clearData ();
            executeClient("client.quest.action", true);
        } else if (item.type === "perform") {
            if (questData.data.Reward) {
                QuestCompilityData = {
                    actorName: questData.actorName, 
                    Desc: questData.data.Desc,
                    Reward: questData.data.Reward
                };
                clearData (false);
            } else {
                executeClient("client.quest.perform", true);
                clearData ();
            }
        } else {
            clearData ();
            executeClient("client.quest.close");
        }
    }
    
    const clearData = (clearCompilityData = true) => {
        if (clearCompilityData)
            QuestCompilityData = false;
        questData = {
            actorName: 0,
            data: 0,
            select: 0
        };  

        executeClient ("sounds.stopQuest");

        titleData = []
        selectTitleData = 0;
        //window.router.setHud ();
    }

    /**
     * aName (string) - Библиотека бота
     * qID (int) - Номер квеста
     * status (bool) - Взят ли квестэ
     * compility (int) - Выполнен ли квест (0 - Если нет | 1... - Если выполнен)
     */ 

    const showDialogQuests = (aName, qId, status, compility) => {
        QuestCompilityData = false;
        questData.select = 0;
        questData.actorName = aName;
        if (qId === -1) { //Если квестовая линия не доступна
            questData.data = readQuest(aName, -1);
        } else if (status === 0) {//Если квестовая линия взята но с актером еще не говорили
            questData.data = readQuest(aName, qId);
        } else if (status === 1 && compility == 0) { //Если уже поговорили с актером но квест не выполнен
            questData.data = readQuest(aName, qId);
            if (typeof questData.data.textError !== "undefined") {
                questData.data.text = questData.data.textError;
                questData.data.buttons = questData.data.buttonsError;
                questData.data.sound = questData.data.soundError;
            }
        } else if (status === 1 && compility != 0) { //Если уже поговорили с актером но квест выполнен
            questData.data = readQuest(aName, qId);
            if (typeof questData.data.textSuccess !== "undefined") {
                questData.data.text = questData.data.textSuccess;
                questData.data.buttons = questData.data.buttonsSuccess;
                questData.data.sound = questData.data.soundSuccess || questData.data.soundSucess;
            }
        }

        if (questData.data.sound) 
            executeClient ("sounds.playQuest", questData.data.sound, volumeSound);

        titleData = [
            questData.data.text
        ];
        selectTitleData = 0;
    }

    const resetScroll = async () => {
        await tick();
        if (messageRegion) messageRegion.scrollTop = 0;
        if (answersRegion) answersRegion.scrollTop = 0;
    };

    const onLeft = () => {
        selectTitleData = (selectTitleData - 1 + titleData.length) % titleData.length;
        resetScroll();
    };
    const onRight = () => {
        selectTitleData = (selectTitleData + 1) % titleData.length;
        resetScroll();
    };
    const goCurrent = () => {
        selectTitleData = titleData.length - 1;
        resetScroll();
    };

    $effect(() => {
        if (!viewData) return;
        const { aName, qId, status, compility } = viewData;
        if ([aName, qId, status, compility].some(value => value === undefined)) return;
        // The new server view payload is the only dependency; changes to the
        // local selection/history must not reopen the original quest.
        untrack(() => {
            showDialogQuests(aName, qId, status, compility);
            resetScroll();
        });
    });
</script>

<svelte:window onkeydown={handleArrowKeys} />

{#if questData && questData.data}
    <div id="questsnewdialog">
        <section class="npc-dialog__panel" aria-label="Диалог с персонажем" in:fade={{ duration: 160 }}>
            <header class="npc-dialog__header">
                <h2 class="npc-dialog__name">{getActors(questData.actorName).name}</h2>
                <span class="npc-dialog__tag">NPC</span>
            </header>
            <div class="npc-dialog__message" bind:this={messageRegion} aria-live="polite">
                {titleData[selectTitleData] || ''}
            </div>
            {#if titleData.length > 1}
                <div class="npc-dialog__history">
                    <button type="button" class="npc-dialog__history-button" aria-label="Предыдущая реплика" onclick={onLeft}>←</button>
                    <span>{selectTitleData + 1} / {titleData.length}</span>
                    <button type="button" class="npc-dialog__history-button" aria-label="Следующая реплика" onclick={onRight}>→</button>
                    <span class="npc-dialog__history-label">История реплик</span>
                </div>
            {/if}
            {#if atCurrentMessage}
                <div class={"npc-dialog__answers" + (questData.data.buttons && questData.data.buttons.length === 2 && questData.data.buttons[1].style === "min" ? " split" : "")} bind:this={answersRegion}>
                    {#each (questData.data.buttons || []) as item, index}
                        <button type="button" class={"npc-dialog__answer" + (item.style === "big" ? " wide" : "") + (item.style === "min" ? " short" : "") + (questData.select === index ? " active" : "")}
                            aria-pressed={questData.select === index} onfocus={() => questData.select = index}
                            onclick={() => clickButton(item)}>
                            {item.name}
                        </button>
                    {/each}
                </div>
            {:else}
                <button type="button" class="npc-dialog__answer active" onclick={goCurrent}>К текущей реплике</button>
            {/if}
            <footer class="npc-dialog__footer">
                {#if atCurrentMessage}
                    <span>← → <span>Выбор</span></span>
                    <span>Enter <span>Ответить</span></span>
                {/if}
                <button type="button" class="npc-dialog__close" aria-label="Закрыть диалог" onclick={handleEsc}>Esc <span>Закрыть</span></button>
            </footer>
        </section>
    </div>
{:else if QuestCompilityData}
    <Achivment questData={QuestCompilityData} onEnter={handleEnter} />
{/if}
