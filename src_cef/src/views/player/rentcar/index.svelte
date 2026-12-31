<script>
    import './assets/css/main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import { tick, untrack } from 'svelte';
    import { fade } from 'svelte/transition';
    import { charMoney } from 'store/chars';
    import { format } from 'api/formatter';
    import { executeClient } from 'api/rage';
    import { getVehicleArt } from 'api/vehicle-art.mjs';

    let { viewData } = $props();

    const validQuote = n => Number.isInteger(n) && n >= 0 && n <= 2147483647;
    const parseVehicles = (data) => {
        try {
            const items = typeof data === 'string' ? JSON.parse(data) : data;
            return Array.isArray(items) ? items.filter(item => item && typeof item.Model === 'string' &&
                validQuote(item.Id) && typeof item.IsJob === 'boolean' && Array.isArray(item.Prices) &&
                item.Prices.length === (item.IsJob ? 1 : 8) && item.Prices.every(validQuote)) : [];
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

    // Server prices are per permitted duration, not a local VIP estimate.
    let total = $derived(selected ? selected.Prices[(selected.IsJob ? 1 : hours) - 1] : null);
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
        const quotedPrice = selected.Prices[duration - 1];
        if (!validQuote(quotedPrice)) return;
        if ($charMoney < quotedPrice) {
            window.notificationAdd(1, 9, 'У Вас не достаточно средств!', 3000);
            return;
        }
        // Use the actual server-provided ID, never the display/model name.
        executeClient('client.rentcar.buy', selected.Id, colorId, duration, quotedPrice);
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
                        <div class="rent-price">{dollars(item.Prices[0])}<span> / час</span></div>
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
                    <div class="rent-range-labels"><span>1</span><span>{dollars(selected.Prices[0])} / час</span><span>8</span></div>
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
