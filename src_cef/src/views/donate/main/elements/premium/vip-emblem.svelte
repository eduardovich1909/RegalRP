<script>
    export let id;
</script>
<svg class="regal-vip-emblem" data-tier={id} viewBox="0 0 96 96" fill="none" aria-hidden="true">
    {#if id===0}
        <rect x="16" y="20" width="64" height="56" rx="11" fill="#21443f" stroke="#89d8c1" stroke-width="3"/><path d="M16 35H80M32 15v16m32-16v16m-29 21 10 10 19-22" stroke="#b1f4d9" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>
    {:else if id===1}
        <path d="M48 10 78 25v24c0 17-14 29-30 37C32 78 18 66 18 49V25Z" fill="#414952" stroke="#d0d7e2" stroke-width="3"/><path d="m48 28 6 13 15 2-11 10 3 15-13-7-13 7 3-15-11-10 15-2Z" fill="#c7d3e0" stroke="#fff" stroke-width="2"/>
    {:else if id===2}
        <path d="m15 65 6-38 19 16L48 16l8 27 19-16 6 38-33 12Z" fill="#805a24" stroke="#f3c96a" stroke-width="3"/><path d="M28 65h40m-20-18 7 10-7 10-7-10Z" fill="#ffdd8a" stroke="#ffe6a7" stroke-width="3"/>
    {:else if id===3}
        <path d="m48 8 33 19v40L48 88 15 67V27Z" fill="#405066" stroke="#bed4ed" stroke-width="3"/><path d="M48 20v56M28 35l40 26M68 35 28 61" stroke="#e4f3ff" stroke-width="3"/><circle cx="48" cy="48" r="12" fill="#dceaff" stroke="#fff" stroke-width="2"/>
    {:else if id===4}
        <path d="M13 35 30 15h36l17 20-35 49Z" fill="#315a73" stroke="#9de8fa" stroke-width="3"/><path d="M13 35h70M30 15l8 20 10 49L58 35l8-20M38 35 48 15l10 20" stroke="#d0faff" stroke-width="2"/>
    {/if}
</svg>
