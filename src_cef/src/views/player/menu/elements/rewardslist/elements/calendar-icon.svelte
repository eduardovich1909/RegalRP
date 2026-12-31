<script>
    export let name = 'gift';
</script>
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    {#if name==='gift'}<path d="M4.5 11h15v9h-15zM3 7h18v4H3zm9 0v13M12 7c-2.8 0-5.5-.3-5.5-2.4A2.4 2.4 0 0 1 9 2.3c1.8 0 3 2.2 3 4.7Zm0 0c2.8 0 5.5-.3 5.5-2.4A2.4 2.4 0 0 0 15 2.3c-1.8 0-3 2.2-3 4.7Z"/>
    {:else if name==='check'}<path d="m6 12 4 4 8-8"/>
    {:else}<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3M12 14v3"/>{/if}
</svg>
