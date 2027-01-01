<script>export let kind='house';</script>
<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
{#if kind==='house'}<path fill-rule="evenodd" d="M2.5 10.1 11.1 2.8a1.4 1.4 0 0 1 1.8 0l8.6 7.3a1 1 0 0 1-.7 1.8h-1.6v8a1 1 0 0 1-1 1h-3.1v-5.8a1 1 0 0 0-1-1h-2.2a1 1 0 0 0-1 1v5.8H5.8a1 1 0 0 1-1-1v-8H3.2a1 1 0 0 1-.7-1.8Z"/>
{:else if kind==='people'}<circle cx="8" cy="6.8" r="3.3"/><circle cx="17.7" cy="7.5" r="2.8"/><path d="M2 19.8v-2.4a6 6 0 0 1 12 0v2.4a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1ZM16 20.8v-3.4a8 8 0 0 0-1.7-5 5.2 5.2 0 0 1 7.7 4.5v3a1 1 0 0 1-1 1z"/>
{:else if kind==='person'}<circle cx="12" cy="7" r="4.3"/><path d="M3.9 20.2v-3.3a8.1 8.1 0 0 1 16.2 0v3.3a1.6 1.6 0 0 1-1.6 1.6h-13a1.6 1.6 0 0 1-1.6-1.6Z"/>
{:else if kind==='pin'}<path fill-rule="evenodd" d="M12 1.9a8 8 0 0 1 8 8c0 5.5-8 12.2-8 12.2S4 15.4 4 9.9a8 8 0 0 1 8-8Zm0 4.4a3.6 3.6 0 1 0 0 7.2 3.6 3.6 0 0 0 0-7.2Z"/>
{:else if kind==='tools'}<path fill-rule="evenodd" d="M21.3 7.8a6.6 6.6 0 0 1-8.6 6.2l-6.5 6.6a2.6 2.6 0 1 1-3.7-3.7l6.6-6.5a6.6 6.6 0 0 1 7-8.6l-3.2 3.3 1 3.1 3.1 1.1 3.4-3.3c.5.6.9 1.1.9 1.8ZM4.3 17.8a1.2 1.2 0 1 0 1.7 1.7 1.2 1.2 0 0 0-1.7-1.7Z"/>
{:else if kind==='lock'}<path fill-rule="evenodd" d="M7 10V7a5 5 0 0 1 10 0v3h1a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2v-8a2 2 0 0 1 2-2Zm2 0h6V7a3 3 0 1 0-6 0Zm2 5v4h2v-4z"/>
{:else if kind==='parking'}<path fill-rule="evenodd" d="M5 2h14a3 3 0 0 1 3 3v14a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3V5a3 3 0 0 1 3-3Zm3 4v12h2v-4h3.5a4 4 0 0 0 0-8Zm2 2h3.5a2 2 0 0 1 0 4H10Z"/>
{:else}<path d="m12 2 10 4.5v11L12 22 2 17.5v-11Zm-1 10v7l-7-3.1v-7Zm2 0 7-3.1v7L13 19Z"/>{/if}
</svg>
