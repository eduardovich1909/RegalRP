<script>
    import './assets/css/main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import { tick, untrack } from 'svelte';
    import { fade } from 'svelte/transition';
    import { accountVip } from 'store/account';
    import { charMoney, charLVL } from 'store/chars';
    import { format } from 'api/formatter';
    import { executeClient } from 'api/rage';
    import { getVehicleArt } from 'api/vehicle-art.mjs';

    let { viewData } = $props();

    const parseVehicles = (data) => {
        try {
            const items = typeof data === 'string' ? JSON.parse(data) : data;
            return Array.isArray(items) ? items.filter(item => item && typeof item.Model === 'string' &&
                item.Id !== undefined && Number.isFinite(Number(item.Price)) && Number(item.Price) >= 0) : [];
        } catch (_) {
            return [];
        }
    };

    let vehicles = $derived(parseVehicles(viewData));
    let rentalRows = $derived(vehicles.map(item => ({item, art: getVehicleArt(item.Model)})));
    let selectedIndex = $state(-1);
    let hours = $state(1);
    let colorId = $state(0);
    let grid = $state();
    let detailBack = $state();
    let previousScroll = 0;
    let failedPhotos = $state({});
    let failedLogos = $state({});
    let selected = $derived(vehicles[selectedIndex] || null);
    let selectedArt = $derived(selected ? getVehicleArt(selected.Model) : null);

    const colors = [
        '#000', '#fff', '#e60000', '#ff7300', '#f0f000',
        '#00e600', '#00cdff', '#0000e6', '#be3ca5'
    ];

    // Keep the existing client preview pricing formula and server event
    // contract. The server remains authoritative for settlement.
    const rentCash = (price) => {
        let value = Number(price);
        switch ($accountVip) {
            case 1: value = Math.round(value * 0.95); break;
            case 2: value = Math.round(value * 0.9); break;
            case 3: value = Math.round(value * 0.85); break;
            case 4:
            case 5: value = Math.round(value * 0.8); break;
        }
        const level = $charLVL;
        if (level <= 2) return Math.round(value);
        if (level <= 4) return Math.round(value * 1.5);
        if (level <= 6) return Math.round(value * 2);
        if (level <= 9) return Math.round(value * 4.5);
        if (level <= 19) return Math.round(value * 6);
        return Math.round(value * 8);
    };

    let total = $derived(selected ? rentCash(selected.Price * (selected.IsJob ? 1 : hours)) : 0);
    const hourWord = value => value === 1 ? 'час' : value >= 2 && value <= 4 ? 'часа' : 'часов';
    const dollars = value => '$' + format('money', value);

    $effect(() => {
        // A new server payload must not retain a selected vehicle, stale
        // duration or color from an earlier list.
        const data = viewData;
        untrack(() => {
            selectedIndex = -1;
            hours = 1;
            colorId = 0;
            failedPhotos = {};
            failedLogos = {};
            previousScroll = 0;
            if (grid) grid.scrollTop = 0;
        });
    });

    const openDetails = async (index) => {
        if (!vehicles[index]) return;
        previousScroll = grid ? grid.scrollTop : 0;
        hours = 1;
        colorId = 0;
        selectedIndex = index;
        await tick();
        if (detailBack) detailBack.focus();
    };

    const closeDetails = async () => {
        const previousIndex = selectedIndex;
        selectedIndex = -1;
        await tick();
        if (grid) {
            grid.scrollTop = previousScroll;
            const button = grid.querySelectorAll('.rent-card__button')[previousIndex];
            if (button) button.focus({ preventScroll: true });
        }
    };

    const onBuy = () => {
        if (!selected) return;
        const duration = selected.IsJob ? 1 : Number(hours);
        if (!Number.isInteger(duration) || duration < 1 || duration > 8) return;
        if ($charMoney < rentCash(selected.Price * duration)) {
            window.notificationAdd(1, 9, 'У Вас не достаточно средств!', 3000);
            return;
        }
        // Use the actual server-provided ID, never the display/model name.
        executeClient('client.rentcar.buy', selected.Id, colorId, duration);
    };

    const onExit = () => executeClient('client.rentcar.exit');

    const handleKeyDown = (event) => {
        if (event.key !== 'Escape' || event.repeat) return;
        event.preventDefault();
        if (selected) closeDetails();
        else onExit();
    };
</script>

<svelte:window onkeydown={handleKeyDown} />

<div id="arenda-page">
    <div class="rent-panel" role="dialog" aria-modal="true" aria-label="Аренда транспорта" hidden={Boolean(selected)}>
        <header class="rent-header">
            <div>
                <h1>Аренда транспорта</h1>
                <p>Срок и цвет выбираются при оформлении. Управление арендой — в телефоне. Оплаченное время сохраняется после выхода.</p>
            </div>
            <button type="button" class="rent-close" aria-label="Закрыть аренду" onclick={onExit}>Закрыть <kbd>Esc</kbd></button>
        </header>
        <div class="rent-grid" bind:this={grid}>
            {#each rentalRows as {item, art}, index}
                <article class="rent-card">
                    <header class="rent-card__header">
                        <div class="rent-card__identity">
                            <h2>{art.name}</h2>
                            {#if art.brandName}<span>{art.brandName}</span>{/if}
                        </div>
                        {#if art.logo && !failedLogos[art.logo]}
                            <img class="rent-brand-logo" src={art.logo} alt={art.brandName || ''} onerror={() => failedLogos[art.logo] = true} />
                        {/if}
                    </header>
                    <div class="rent-card__image">
                        {#if art.photo && !failedPhotos[art.photo]}
                            <img class="rent-photo" src={art.photo} alt={art.name} onerror={() => failedPhotos[art.photo] = true} />
                        {:else}
                            <span class="rent-empty-photo">Изображение отсутствует</span>
                        {/if}
                    </div>
                    <footer class="rent-card__footer">
                        <div class="rent-price">{dollars(rentCash(item.Price))}<span> / час</span></div>
                        <button type="button" class="rent-card__button" onclick={() => openDetails(index)}>Арендовать</button>
                    </footer>
                </article>
            {:else}
                <div class="rent-empty">Нет доступного транспорта</div>
            {/each}
        </div>
    </div>

    {#if selected && selectedArt}
        <div class="rent-detail" role="dialog" aria-modal="true" aria-label="Оформление аренды" in:fade={{ duration: 150 }}>
            <header class="rent-header">
                <h1>Аренда транспорта</h1>
                <button type="button" class="rent-close" aria-label="Назад к каталогу" bind:this={detailBack} onclick={closeDetails}>Назад <kbd>Esc</kbd></button>
            </header>
            <div class="rent-detail__identity">
                <div class="rent-card__identity">
                    <h2>{selectedArt.name}</h2>
                    {#if selectedArt.brandName}<span>{selectedArt.brandName}</span>{/if}
                </div>
                {#if selectedArt.logo && !failedLogos[selectedArt.logo]}
                    <img class="rent-brand-logo" src={selectedArt.logo} alt={selectedArt.brandName || ''} onerror={() => failedLogos[selectedArt.logo] = true} />
                {/if}
            </div>
            <div class="rent-detail__image">
                {#if selectedArt.photo && !failedPhotos[selectedArt.photo]}
                    <img class="rent-photo" src={selectedArt.photo} alt={selectedArt.name} onerror={() => failedPhotos[selectedArt.photo] = true} />
                {:else}
                    <span class="rent-empty-photo">Изображение отсутствует</span>
                {/if}
            </div>
            {#if !selected.IsJob}
                <section class="rent-duration">
                    <div class="rent-detail__label"><label for="rent-hours">Срок аренды</label><strong>{hours} {hourWord(hours)}</strong></div>
                    <input type="range" id="rent-hours" min="1" max="8" step="1" bind:value={hours} aria-label="Срок аренды" />
                    <div class="rent-range-labels"><span>1</span><span>{dollars(rentCash(selected.Price))} / час</span><span>8</span></div>
                </section>
            {/if}
            <section class="rent-color" aria-label="Цвет транспорта">
                <div class="rent-detail__label">Цвет транспорта</div>
                <div class="rent-color__list">
                    {#each colors as value, index}
                        <button type="button" class={"rent-color__button" + (colorId === index ? " active" : "")}
                            aria-label={"Цвет " + (index + 1)} aria-pressed={colorId === index}
                            style:background={value} onclick={() => colorId = index}></button>
                    {/each}
                </div>
            </section>
            <button type="button" class="rent-buy" aria-label="Арендовать сейчас" onclick={onBuy}>
                <span>Арендовать</span><strong class="rent-total">{dollars(total)}</strong>
            </button>
        </div>
    {/if}
</div>
