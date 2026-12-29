<script>
    import { onDestroy } from 'svelte';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import './main.sass';
    import './character-menu.css';
    import './fonts/inv/style.css';
    import './fonts/items/style.css';
    import './fonts/gamemenu/style.css';
    import '@/views/assets/fonts/regal-inter/font.sass';

    import { serverDateTime, isEvent } from 'store/server';
    import { TimeFormat } from 'api/moment';
    import { charFractionID, charOrganizationID, charName, charLVL } from 'store/chars';
    import { executeClient } from 'api/rage';
    import { onInputBlur } from './elements/fractions/data';

    import Inventory from "./elements/inventory/inventory.svelte";
    import Stats from "./elements/stats.svelte";
    import Settings from "./elements/settings/index.svelte";
    import Quests from "./elements/quests/index.svelte";
    import Events from "./elements/events.svelte";
    import RewardsList from "./elements/rewardslist/index.svelte";
    import Table from "./elements/fractions/index.svelte";

    export let visible = false;
    export let inventoryVisible = false;

    const Views = {Stats, Settings, Quests, Events, RewardsList, Fractions:Table, Organization:Table};
    const pages = [
        {id:'Stats', label:'Персонаж', icon:'gamemenu-stats', detail:'Профиль, имущество, навыки'},
        {id:'Quests', label:'Задания', icon:'gamemenu-quest', detail:'Прогресс заданий'},
        {id:'RewardsList', label:'Награды', icon:'gamemenu-gift', detail:'Ежедневные награды'},
        {id:'Fractions', label:'Фракция', icon:'gamemenu-friends', detail:'Состав и управление'},
        {id:'Organization', label:'Организация', icon:'gamemenu-friends', detail:'Состав и управление'},
        {id:'Events', label:'Мероприятие', icon:'gamemenu-event', detail:'Активное мероприятие'},
        {id:'Settings', label:'Настройки', icon:'gamemenu-settings', detail:'Игра и управление'}
    ];

    let selectView = 'Stats';
    let profileTab = 'Основное';
    const profileTabs = ['Основное', 'Статистика', 'Имущество', 'Навыки', 'Лицензии'];
    let wasVisible = false;
    let isFocusInput = false;
    let timeQE = 0;
    $: availablePages = pages.filter(page =>
        (page.id !== 'Fractions' || $charFractionID > 0) &&
        (page.id !== 'Organization' || $charOrganizationID > 0) &&
        (page.id !== 'Events' || $isEvent));
    $: currentPage = pages.find(page => page.id === selectView) || pages[0];

    // Live server/client callers (fractions, organizations and award popups) retain
    // their direct entry point. They never reopen the inventory tab on F2.
    function showPage(page) {
        const requested = page === 'EverydayReward' ? 'RewardsList' : page;
        if (Object.prototype.hasOwnProperty.call(Views, requested)) selectView = requested;
    }
    window.gameMenuView = showPage;
    window.onFocusInput = value => {isFocusInput = value;};

    $: if (wasVisible !== visible) {
        wasVisible = visible;
        timeQE = Date.now() + 250;
        if (!visible) {
            selectView = 'Stats';
            profileTab = 'Основное';
            isFocusInput = false;
            onInputBlur();
        }
    }

    function onKeyUp(event) {
        if (!visible || inventoryVisible || isFocusInput || Date.now() < timeQE) return;
        if (['INPUT','TEXTAREA','SELECT'].includes(document.activeElement?.tagName) || document.activeElement?.isContentEditable) return;
        const delta = event.keyCode === 81 ? -1 : event.keyCode === 69 ? 1 : 0;
        if (!delta) return;
        const i = availablePages.findIndex(page => page.id === selectView);
        if (availablePages[i + delta]) showPage(availablePages[i + delta].id);
    }

    onDestroy(() => {
        if (window.gameMenuView === showPage) window.gameMenuView = undefined;
    });
</script>

<svelte:window on:keyup={onKeyUp} />
<!-- Inventory remains mounted to receive initialization, backpack and trade events
     even when neither menu is visible. Its own markup renders only for I. -->
<div id="box-menu" class:regal-inventory-host={inventoryVisible} class:regal-character-host={visible && !inventoryVisible}
     style="display:{visible || inventoryVisible ? 'flex' : 'none'}">
    <Inventory visible={inventoryVisible} />
    {#if visible && !inventoryVisible}
        <section class="regal-character-shell" aria-label="Меню персонажа">
            <aside class="regal-character-sidebar">
                <div class="regal-character-player">
                    <span class="gamemenu-stats" aria-hidden="true"></span>
                    <div><strong>{$charName || 'Персонаж'}</strong><small>Уровень {$charLVL}</small></div>
                </div>
                <nav aria-label="Разделы персонажа">
                    {#each availablePages as page (page.id)}
                        <button class="regal-character-nav" class:active={selectView === page.id}
                            aria-current={selectView === page.id ? 'page' : undefined}
                            type="button" on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={() => showPage(page.id)}>
                            <span class={page.icon} aria-hidden="true"></span>
                            <span>{page.label}</span>
                        </button>
                        {#if page.id === 'Stats' && selectView === 'Stats'}
                            <div class="regal-character-subnav" role="navigation" aria-label="Разделы профиля">
                                {#each profileTabs as tab}
                                    <button type="button" class="regal-stat-tab" class:active={profileTab===tab} aria-current={profileTab===tab?'page':undefined} on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>profileTab=tab}>{tab}</button>
                                {/each}
                            </div>
                        {/if}
                    {/each}
                </nav>
                <div class="regal-character-side-footer">
                    <div class="regal-character-keys"><kbd>Q</kbd><kbd>E</kbd><span>Переключение</span></div>
                </div>
            </aside>
            <main class="regal-character-main">
                <header class="regal-character-header">
                    <div>
                        <h1>{selectView === "Stats" ? profileTab : currentPage.label}</h1>
                    </div>
                    <div class="regal-character-header-right">
                        <div class="regal-character-clock">
                            <strong>{TimeFormat($serverDateTime, 'H:mm')}</strong>
                            <small>{TimeFormat($serverDateTime, 'DD.MM.YYYY')}</small>
                        </div>
                        <button type="button" class="regal-character-close" title="Закрыть" aria-label="Закрыть меню персонажа"
                            on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={() => executeClient('escape')}><kbd>ESC</kbd><span>×</span></button>
                    </div>
                </header>
                <div class="regal-character-content" class:regal-character-legacy={selectView !== 'Stats'}>
                    {#if selectView === "Stats"}<Stats {visible} selectedTab={profileTab} />{:else}<svelte:component this={Views[selectView]} {visible} {selectView} />{/if}
                </div>
            </main>
        </section>
    {/if}
</div>
