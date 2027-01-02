<script>
    import { onDestroy } from 'svelte';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import './main.sass';
    import './character-menu.css';
    import CharacterIcon from './character-icon.svelte';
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
    import BattlePass from "./elements/battlepass/index.svelte";
    import Store from "@/views/donate/main/index.svelte";
    import RbHistory from "@/views/donate/main/elements/history/index.svelte";
    import MiniGames from "./elements/minigames.svelte";
    import Reports from "./elements/reports/index.svelte";
    import Table from "./elements/fractions/index.svelte";

    export let visible = false;
    export let inventoryVisible = false;

    const Views = {Stats, Settings, Quests, Events, RewardsList, BattlePass, Store, MiniGames, Reports, Fractions:Table, Organization:Table};
    const pages = [
        {id:'Stats', label:'Персонаж', icon:'person', detail:'Профиль, имущество, навыки'},
        {id:'Quests', label:'Задания', icon:'quests', detail:'Прогресс заданий'},
        {id:'RewardsList', label:'Награды', icon:'rewards', detail:'Ежедневные награды'},
        {id:'BattlePass', label:'Боевой пропуск', icon:'battlepass', detail:'Сезонный прогресс'},
        {id:'Reports', label:'Репорты', icon:'reports', detail:'Обращения к администрации'},
        {id:'Store', label:'Магазин', icon:'store', detail:'Товары и услуги'},
        {id:'MiniGames', label:'Мини-игры', icon:'gamepad', detail:'Игры'},
        {id:'Fractions', label:'Фракция', icon:'group', detail:'Состав и управление'},
        {id:'Organization', label:'Организация', icon:'group', detail:'Состав и управление'},
        {id:'Events', label:'Мероприятие', icon:'events', detail:'Активное мероприятие'},
        {id:'Settings', label:'Настройки', icon:'settings', detail:'Игра и управление'}
    ];

    let selectView = 'Stats';
    let profileTab = 'Основное';
    let settingsTab = 'Main';
    let battlePassTab = 'rewards';
    let expandedGroup = 'Stats';
    const groupPages = new Set(['Stats','BattlePass','Store','Settings']);
    const battlePassTabs = [
        {id:'rewards',label:'Награды',aria:'Награды боевого пропуска'},
        {id:'tasks',label:'Задания',aria:'Задания боевого пропуска'},
        {id:'missions',label:'Сеть заданий',aria:'Сеть заданий боевого пропуска'}
    ];
    let storeTab = 'MainMenu', storeRevision = 0, storePopupOpen = false;
    const storeTabs = [{id:'MainMenu',label:'Обзор'},{id:'Shop',label:'Услуги'},{id:'Personal',label:'Наборы'},{id:'Cases',label:'Кейсы'},{id:'Premium',label:'Подписки и VIP'},{id:'History',label:'Детализация'}];
    function selectStoreTab(id){storeTab=id;storeRevision++;}
    const settingsTabs = [{id:'Main',label:'Персонаж',aria:'Настройки персонажа'},{id:'Hud',label:'HUD',aria:'Настройки худа'},{id:'Chat',label:'Чат',aria:'Настройки чата'},{id:'Sound',label:'Игра и звук',aria:'Настройки игры и звуков'},{id:'Pricel',label:'Прицел',aria:'Настройки прицела'},{id:'Acc',label:'Аккаунт',aria:'Настройки аккаунта'}];
    const profileTabs = ['Основное', 'Статистика', 'Имущество', 'Навыки', 'Лицензии'];
    let wasVisible = false;
    $: availablePages = pages.filter(page =>
        (page.id !== 'Fractions' || $charFractionID > 0) &&
        (page.id !== 'Organization' || $charOrganizationID > 0) &&
        (page.id !== 'Events' || $isEvent));
    $: currentPage = pages.find(page => page.id === selectView) || pages[0];

    // Live server/client callers (fractions, organizations and award popups) retain
    // their direct entry point. They never reopen the inventory tab on F2.
    function showPage(page) {
        const requested = page === 'EverydayReward' ? 'RewardsList' : page;
        if (Object.prototype.hasOwnProperty.call(Views, requested)) {
            if(requested!=='Store')storePopupOpen=false;
            selectView=requested;
            expandedGroup=groupPages.has(requested)?requested:null;
        }
    }
    function selectNavigation(page) {
        if(selectView===page&&groupPages.has(page)) {
            expandedGroup=expandedGroup===page?null:page;
            return;
        }
        showPage(page);
    }
    window.gameMenuView = showPage;

    $: if (wasVisible !== visible) {
        wasVisible = visible;
        if (!visible) {
            selectView = 'Stats';
            profileTab = 'Основное';
            settingsTab = 'Main';
            battlePassTab = 'rewards';
            expandedGroup = 'Stats';
            selectStoreTab('MainMenu');
            storePopupOpen=false;
            onInputBlur();
        }
    }

    onDestroy(() => {
        if (window.gameMenuView === showPage) window.gameMenuView = undefined;
    });
</script>

<!-- Inventory remains mounted to receive initialization, backpack and trade events
     even when neither menu is visible. Its own markup renders only for I. -->
<div id="box-menu" class:regal-inventory-host={inventoryVisible} class:regal-character-host={visible && !inventoryVisible}
     style="display:{visible || inventoryVisible ? 'flex' : 'none'}">
    <Inventory visible={inventoryVisible} />
    {#if visible && !inventoryVisible}
        <section class="regal-character-shell" aria-label="Меню персонажа">
            <aside class="regal-character-sidebar">
                <div class="regal-character-player">
                    <span aria-hidden="true"><CharacterIcon name="person" /></span>
                    <div><strong>{$charName || 'Персонаж'}</strong><small>Уровень {$charLVL}</small></div>
                </div>
                <nav aria-label="Разделы персонажа">
                    {#each availablePages as page (page.id)}
                    <div class="regal-nav-group" class:seasonal={page.id==='BattlePass'} data-nav={page.id}>
                        <button class="regal-character-nav" class:active={selectView === page.id}
                            aria-current={selectView === page.id ? 'page' : undefined}
                            aria-expanded={groupPages.has(page.id)?expandedGroup===page.id:undefined}
                            aria-controls={groupPages.has(page.id)?'regal-subnav-'+page.id:undefined}
                            type="button" on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={() => selectNavigation(page.id)}>
                            <CharacterIcon name={page.icon} />
                            <span class="regal-nav-label">{page.label}</span>
                            <span class="regal-nav-chevron" class:disclosure={groupPages.has(page.id)} class:opened={expandedGroup===page.id} aria-hidden="true"></span>
                        </button>
                        {#if page.id === 'Stats' && selectView === 'Stats'&&expandedGroup===page.id}
                            <div id="regal-subnav-Stats" class="regal-character-subnav" role="navigation" aria-label="Разделы профиля">
                                {#each profileTabs as tab}
                                    <button type="button" class="regal-stat-tab" class:active={profileTab===tab} aria-current={profileTab===tab?'page':undefined} on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>profileTab=tab}>{tab}</button>
                                {/each}
                            </div>
                        {:else if page.id === 'BattlePass' && selectView === 'BattlePass'&&expandedGroup===page.id}
                            <div id="regal-subnav-BattlePass" class="regal-character-subnav" role="navigation" aria-label="Разделы боевого пропуска">
                                {#each battlePassTabs as tab (tab.id)}
                                    <button type="button" class="regal-stat-tab" class:active={battlePassTab===tab.id} aria-current={battlePassTab===tab.id?'page':undefined} aria-label={tab.aria} on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>battlePassTab=tab.id}>{tab.label}</button>
                                {/each}
                            </div>
                        {:else if page.id === 'Store' && selectView === 'Store'&&expandedGroup===page.id}
                            <div id="regal-subnav-Store" class="regal-character-subnav" role="navigation" aria-label="Разделы магазина">
                                {#each storeTabs as tab (tab.id)}
                                    <button type="button" class="regal-stat-tab" class:active={storeTab===tab.id} aria-current={storeTab===tab.id?'page':undefined} on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>selectStoreTab(tab.id)}>{tab.label}</button>
                                {/each}
                            </div>
                        {:else if page.id === 'Settings' && selectView === 'Settings'&&expandedGroup===page.id}
                            <div id="regal-subnav-Settings" class="regal-character-subnav" role="navigation" aria-label="Разделы настроек">
                                {#each settingsTabs as tab (tab.id)}
                                    <button type="button" class="regal-stat-tab" class:active={settingsTab===tab.id} aria-current={settingsTab===tab.id?'page':undefined} aria-label={tab.aria} on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>settingsTab=tab.id}>{tab.label}</button>
                                {/each}
                            </div>
                        {/if}
                    </div>
                    {/each}
                </nav>
            </aside>
            <main class="regal-character-main" class:regal-history-main={selectView==='Store'&&storeTab==='History'}>
                <header class="regal-character-header">
                    <div>
                        <h1>{selectView === "Stats" ? profileTab : selectView === "Settings" ? settingsTabs.find(tab=>tab.id===settingsTab)?.label : selectView === "Store" ? storeTabs.find(tab=>tab.id===storeTab)?.label : currentPage.label}</h1>
                    </div>
                    <div class="regal-character-header-right">
                        <div class="regal-character-clock">
                            <strong>{TimeFormat($serverDateTime, 'H:mm')}</strong>
                            <small>{TimeFormat($serverDateTime, 'DD.MM.YYYY')}</small>
                        </div>
                        <button type="button" class="regal-character-close" title="Закрыть" aria-label="Закрыть меню персонажа" style:visibility={storePopupOpen?"hidden":"visible"} disabled={storePopupOpen} aria-hidden={storePopupOpen}
                            on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={() => executeClient('escape')}><kbd>ESC</kbd><span>×</span></button>
                    </div>
                </header>
                <div class="regal-character-content" class:regal-character-legacy={selectView !== 'Stats' && selectView !== 'BattlePass' && selectView !== 'Store' && selectView !== 'MiniGames' && selectView !== 'Reports'}>
                    {#if selectView === "Stats"}<Stats {visible} selectedTab={profileTab} />{:else if selectView === "BattlePass"}<BattlePass section={battlePassTab} onSection={id=>battlePassTab=id}/>{:else if selectView === "Settings"}<Settings selectedCategory={settingsTab}/>{:else if selectView === "Store" && storeTab === "History"}<RbHistory />{:else if selectView === "Store"}<Store embedded={true} section={storeTab} revision={storeRevision} onSection={id=>storeTab=id} onPopup={open=>storePopupOpen=open}/>{:else}<svelte:component this={Views[selectView]} {visible} {selectView} />{/if}
                </div>
            </main>
        </section>
    {/if}
</div>
