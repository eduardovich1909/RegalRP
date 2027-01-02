<script>
    export let name = 'person';
</script>
<svg class="regal-character-icon" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    {#if name === 'person'}
        <circle cx="12" cy="7.5" r="3.5"/><path d="M4.5 20v-1.6a5.4 5.4 0 0 1 5.4-5.4h4.2a5.4 5.4 0 0 1 5.4 5.4V20z"/>
    {:else if name === 'quests'}
        <rect x="5.5" y="4.5" width="13" height="16" rx="2"/><rect x="9" y="2.5" width="6" height="4" rx="1"/><path d="m8.6 11 1.2 1.2 2.2-2.4m1.7 1.1h1.8m-6.9 5 1.2 1.2 2.2-2.4m1.7 1.1h1.8"/>
    {:else if name === 'rewards'}
        <path d="M4.5 11h15v9h-15zM3 7h18v4H3zm9 0v13"/><path d="M12 7c-2.8 0-5.5-.3-5.5-2.4A2.4 2.4 0 0 1 9 2.3c1.8 0 3 2.2 3 4.7Zm0 0c2.8 0 5.5-.3 5.5-2.4A2.4 2.4 0 0 0 15 2.3c-1.8 0-3 2.2-3 4.7Z"/>
    {:else if name === 'battlepass'}
        <path d="M12 2.8 20 6v6.2c0 4.7-3.8 7.7-8 9-4.2-1.3-8-4.3-8-9V6z"/><path d="m12 7 1.65 3.35 3.7.54-2.67 2.61.63 3.7L12 15.45 8.69 17.2l.63-3.7-2.67-2.61 3.7-.54z"/>
    {:else if name === 'reports'}
        <path d="M4 5h16v12H9l-5 4zM8 9h8m-8 4h5"/>
    {:else if name === 'store'}
        <path d="M3.5 9.5h17l-1.6 11h-14zM8 9.5V7a4 4 0 0 1 8 0v2.5"/><path d="M9 14h6"/>
    {:else if name === 'gamepad'}
        <path d="M7 6h10a4 4 0 0 1 3.7 3l1.2 5.6c.9 4-2.4 5-4.4 2.6l-2-2.3h-7l-2 2.3c-2 2.4-5.3 1.4-4.4-2.6L3.3 9A4 4 0 0 1 7 6zM8 9v5m-2.5-2.5h5M16 10h.1m3 3h.1"/>
    {:else if name === 'group'}
        <circle cx="10" cy="7.5" r="3.1"/><path d="M3 19v-1.3a5 5 0 0 1 5-5h4a5 5 0 0 1 5 5V19ZM16 4.6a3 3 0 0 1 0 5.8m1 2.5a4.8 4.8 0 0 1 4 4.8V19"/>
    {:else if name === 'events'}
        <rect x="4" y="5" width="16" height="15" rx="2"/><path d="M8 3v4m8-4v4M4 10h16m-12 4h3m2 0h3m-8 3h3"/>
    {:else if name === 'settings'}
        <circle cx="12" cy="12" r="3"/><path d="M10 3.5h4l.6 2.5 1.9 1.1 2.5-.7 2 3.5-1.9 1.8v.6l.1 1.1 1.8 1.7-2 3.5-2.5-.7-1.9 1.1-.6 2.5h-4l-.6-2.5-1.9-1.1-2.5.7-2-3.5 1.9-1.8v-1.5L3 9.9l2-3.5 2.5.7 1.9-1.1z"/>
    {/if}
</svg>
