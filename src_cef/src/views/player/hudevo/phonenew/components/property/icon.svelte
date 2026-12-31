<script>export let kind='house';</script>
<svg viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.7" fill="none" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
{#if kind==='house'}<path d="M3 11 12 3l9 8v10H3zM9 21v-7h6v7"/>
{:else if kind==='business'}<rect x="4" y="6" width="16" height="15" rx="2"/><path d="M9 6V3h6v3m-7 5h2m4 0h2m-8 4h2m4 0h2"/>
{:else if kind==='lock'}<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3M12 14v3"/>
{:else if kind==='people'}<circle cx="9" cy="8" r="3"/><path d="M3 21v-3a6 6 0 0 1 12 0v3m1-16a3 3 0 0 1 0 6m5 10v-3a6 6 0 0 0-5-6"/>
{:else if kind==='chart'}<path d="M3 3v18h18M7 16l4-5 4 3 5-7"/>
{:else if kind==='box'}<path d="M3 6 12 2l9 4v12l-9 4-9-4zM3 6l9 4 9-4M12 10v12"/>
{:else if kind==='pin'}<path d="M19 9a7 7 0 1 0-14 0c0 5 7 12 7 12s7-7 7-12z"/><circle cx="12" cy="9" r="2.5"/>
{:else if kind==='parking'}<rect x="3" y="3" width="18" height="18" rx="4"/><path d="M9 17V7h4a3 3 0 1 1 0 6H9"/>
{:else}<path d="m4 20 9-9m-2-2a6 6 0 0 1 8-7l-4 4 3 3 4-4a6 6 0 0 1-7 8l-9 9z"/>{/if}
</svg>
