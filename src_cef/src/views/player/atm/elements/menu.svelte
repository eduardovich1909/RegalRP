<script>
    export let onSelectMain;
    export let menuItem;
    // Layout order is presentation only. The original server dispatch indices stay exact.
    const order=[0,1,4,2,3];
</script>
<h1>Выберите операцию</h1>
<p class="regal-atm-subtitle">Управление банковским счётом</p>
<div class="regal-atm-grid">
    {#each order as index}
        <button type="button" class="regal-atm-tile" on:click={() => onSelectMain(index)}>
            <span class={'regal-atm-icon '+menuItem[index].icon} aria-hidden="true"></span><span>{menuItem[index].title}</span>
        </button>
    {/each}
    <button type="button" class="regal-atm-tile" on:click={() => onSelectMain(-1)}><kbd>ESC</kbd><span>Завершить</span></button>
</div>
