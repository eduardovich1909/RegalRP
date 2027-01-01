<script>
    export let type = 'house';
</script>

<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true" focusable="false">
    {#if type === 'business'}
        <path d="M3 9 5 3h14l2 6v2h-2v10h-6v-8H7v8H5V11H3V9Zm5-5L6 9h12l-2-5H8Z"/>
    {:else}
        <path d="M11 2.4a1.5 1.5 0 0 1 2 0l10 8.5a1.5 1.5 0 0 1-1 2.6h-1.6v8a1.5 1.5 0 0 1-1.5 1.5H15v-6a1.4 1.4 0 0 0-1.4-1.4h-3.2A1.4 1.4 0 0 0 9 17v6H5.1a1.5 1.5 0 0 1-1.5-1.5v-8H2a1.5 1.5 0 0 1-1-2.6L11 2.4Z"/>
    {/if}
</svg>
