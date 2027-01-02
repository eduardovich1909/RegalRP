<script>
    export let name = '';
</script>
<svg viewBox="0 0 32 32" width="32" height="32" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    {#if name==='wallet'}<path d="M5 8h20a3 3 0 0 1 3 3v15H5a3 3 0 0 1-3-3V9a3 3 0 0 1 3-3l19-3v5"/><path d="M28 15h-9a4 4 0 0 0 0 8h9M19 19h1"/>
    {:else if name==='home'}<path d="m3 15 13-11 13 11M6 13v15h20V13M13 28V18h6v10"/>
    {:else if name==='work'}<rect x="3" y="10" width="26" height="17" rx="3"/><path d="M11 10V5h10v5M3 16h26M13 16v4h6v-4"/>
    {:else if name==='person'}<circle cx="16" cy="8" r="5"/><path d="M5 28v-4a9 9 0 0 1 9-9h4a9 9 0 0 1 9 9v4z"/>
    {:else if name==='heart'}<path d="M16 28 5 17C-3 9 8 0 16 11 24 0 35 9 27 17Z"/>
    {:else if name==='group'}<circle cx="13" cy="9" r="5"/><path d="M2 28v-4a8 8 0 0 1 8-8h6a8 8 0 0 1 8 8v4zM22 4a5 5 0 0 1 0 10m3 3a7 7 0 0 1 5 7v4"/>
    {:else if name==='crown'}<path d="m3 9 7 7 6-12 6 12 7-7-3 17H6zM7 29h18"/>
    {:else if name==='timer'}<circle cx="16" cy="18" r="11"/><path d="M12 2h8m-4 0v5m8 2 3-3M16 12v7l4 2"/>
    {:else if name==='phone'}<rect x="8" y="2" width="16" height="28" rx="3"/><path d="M13 25h6"/>
    {:else if name==='id'}<rect x="2" y="6" width="28" height="20" rx="3"/><circle cx="10" cy="13" r="3"/><path d="M5 22v-2a5 5 0 0 1 10 0v2m4-8h7m-7 5h7"/>
    {:else if name==='lock'}<rect x="5" y="14" width="22" height="15" rx="3"/><path d="M10 14V8a6 6 0 1 1 12 0v6m-6 6v4"/>
    {:else if name==='level'}<path d="m5 17 11-11 11 11M5 27l11-11 11 11"/>
    {:else if name==='up'}<path d="M16 29V3m-9 10 9-10 9 10"/>
    {:else if name==='down'}<path d="M16 3v26m-9-10 9 10 9-10"/>
    {:else if name==='calendar'}<rect x="3" y="6" width="26" height="23" rx="3"/><path d="M10 2v8m12-8v8M3 14h26m-19 6h3m5 0h3m-11 5h3"/>
    {:else if name==='code'}<path d="M3 4h15l11 11-14 14L3 17z"/><circle cx="10" cy="11" r="2"/>
    {:else if name==='shield'}<path d="M16 3 28 8v10c0 6-6 10-12 13C10 28 4 24 4 18V8zM10 17l4 4 8-8"/>
    {:else if name==='warning'}<path d="M16 3 30 27H2zM16 12v7m0 4h.1"/>
    {:else if name==='target'}<circle cx="16" cy="16" r="11"/><circle cx="16" cy="16" r="5"/><path d="M16 1v6m0 18v6M1 16h6m18 0h6"/>
    {:else if name==='bank'}<path d="M2 11 16 3l14 8zM5 15h22M7 15v11m6-11v11m6-11v11m6-11v11M3 27h26"/>
    {/if}
</svg>
