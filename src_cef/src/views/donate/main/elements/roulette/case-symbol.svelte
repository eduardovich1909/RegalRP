<script>
    export let image='';
    const types={keys_0:'calendar',keys_1:'target',keys_2:'car',keys_3:'box',keys_4:'question',keys_5:'star',keys_6:'gem',keys_7:'bolt',keys_8:'car',keys_9:'shirt',keys_10:'dress',keys_11:'medal',keys_12:'badge',keys_13:'helicopter',keys_14:'shield',keys_15:'cube',keys_16:'snow',keys_17:'gem',keys_18:'gift',keys_19:'snow',keys_20:'gem',keys_21:'gift'};
    $: type=types[image]||'box';
</script>
<svg class="regal-case-symbol" viewBox="0 0 64 64" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    {#if type==='calendar'}<rect x="13" y="17" width="38" height="34" rx="4"/><path d="M21 13v9m22-9v9M13 28h38M24 39l5 5 11-11"/>
    {:else if type==='target'}<circle cx="32" cy="32" r="19"/><circle cx="32" cy="32" r="9"/><path d="M32 7v14m0 22v14M7 32h14m22 0h14"/>
    {:else if type==='car'}<path d="m14 31 6-13h24l6 13v17H14zM14 31h36M20 48v5m24-5v5M22 39h5m10 0h5M11 31h5m32 0h5"/>
    {:else if type==='question'}<circle cx="32" cy="32" r="20"/><path d="M24 26a8 8 0 1 1 13 6c-4 3-5 4-5 8m0 6h.1"/>
    {:else if type==='star'}<path d="m32 10 6.8 14 15.5 2.2-11.2 11 2.6 15.5L32 45.4l-13.7 7.3 2.6-15.5-11.2-11L25.2 24z"/>
    {:else if type==='gem'}<path d="m11 25 10-12h22l10 12-21 28zM11 25h42M21 13l5 12 6 28 6-28 5-12"/>
    {:else if type==='bolt'}<path d="M34 10 14 35h16l-2 19 22-28H34z"/>
    {:else if type==='shirt'}<path d="m24 13-11 5-6 12 10 5 5-7v24h20V28l5 7 10-5-6-12-11-5a8 8 0 0 1-16 0z"/>
    {:else if type==='dress'}<path d="M24 12h5l3 12 3-12h5l-3 17 13 24H14l13-24zM27 29h10"/>
    {:else if type==='medal'}<circle cx="32" cy="26" r="15"/><path d="m24 39-5 15 13-6 13 6-5-15m-8-23 3 7 8 1-6 5 2 8-7-4-7 4 2-8-6-5 8-1z"/>
    {:else if type==='badge'}<path d="M32 10 44 17l7 17-7 14-12 6-12-6-7-14 7-17zM24 32h16m-8-8v16"/>
    {:else if type==='helicopter'}<path d="M9 33h11l12-12h11l11 9v12H31L20 38H9zM32 21V12m-15 0h30M25 48h29m-16-6v6m12-6v6"/>
    {:else if type==='shield'}<path d="M32 10 50 18v15c0 10-8 17-18 21-10-4-18-11-18-21V18zM32 19v26m-10-13h20"/>
    {:else if type==='snow'}<path d="M32 10v44M13 21l38 22M13 43l38-22m-26-7 7 7 7-7m-14 36 7-7 7 7M14 29l10-3-3-10m29 19-10 3 3 10M14 35l10 3-3 10m29-19-10-3 3-10"/>
    {:else if type==='gift'}<path d="M14 29h36v23H14zM10 20h44v9H10zm22 0v32m0-32c-18 0-15-15-6-13 5 1 6 13 6 13Zm0 0c18 0 15-15 6-13-5 1-6 13-6 13Z"/>
    {:else}<path d="m13 22 19-11 19 11v22L32 55 13 44zM13 22l19 11 19-11M32 33v22m-9-39 19 11"/>
    {/if}
</svg>
