<script>
    export let index = 0;
</script>
<svg viewBox="0 0 32 32" width="32" height="32" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" data-license-icon={index}>
    {#if index===0}
        <circle cx="7" cy="21" r="4.3"/><circle cx="25" cy="21" r="4.3"/><path d="M7 21l4-8h8l6 8M18 10l2-4h5M10 10h5M7 21h11l3-7M11 13l2 5h5l-1-5z"/>
    {:else if index===1}
        <path d="M4 17l3.2-7h17.6l3.2 7v7H4zM7 17h18M4 24v3h4v-3m16 0v3h4v-3M8 20h3m10 0h3"/>
    {:else if index===2}
        <path d="M3 8h16v15H3zM19 13h6l4 5v5h-10M21 13v6h8"/><circle cx="9" cy="24" r="3" fill="#1c1c1e"/><circle cx="24" cy="24" r="3" fill="#1c1c1e"/><path d="M3 12h16"/>
    {:else if index===3}
        <path d="M3 19h26l-5 7H8zM9 19v-8h14l4 8M14 11V6h6v5M3 29q3-2 6 0t6 0 6 0 6 0"/>
    {:else if index===4}
        <path d="M4 17a6 6 0 0 1 6-6h7l5 5 7-5v7l-7 3H10a6 6 0 0 1-6-4zM10 11v9m7-9v5h5M15 11V5M5 5h20M10 21v5m9-5v5M6 26h17M29 11V7"/>
    {:else if index===5}
        <path d="M16 3c1.7 0 2.7 2 2.7 4.5V13l10 6v3l-10-3v6l4 3v2l-6.7-1.6L9.3 30v-2l4-3v-6l-10 3v-3l10-6V7.5C13.3 5 14.3 3 16 3Z"/>
    {:else if index===6}
        <path d="M4 7h24v7H16l-2 12H7l3-12H4Z"/><path d="M15 14h6l-2 5h-5"/>
    {:else if index===7}
        <rect x="4" y="6" width="24" height="20" rx="3"/><path d="M12 10v12M6 16h12m3-4h3m-3 5h3m-3 5h3"/>
    {:else if index===8}
        <path d="M13 3h6v9l8-5 3 5-8 5 8 5-3 5-8-5v7h-6v-7l-8 5-3-5 8-5-8-5 3-5 8 5z"/>
    {/if}
</svg>
