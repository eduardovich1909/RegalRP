<script>
    import {displayLink} from 'api/phone-gallery.mjs';
    export let link='';
    export let fit='cover';
    let failed=false;
    $: url=displayLink(link);
    $: if(url)failed=false;
</script>
{#key url}
    {#if url&&!failed}
        <img src={url} alt="" draggable="false" decoding="async" referrerpolicy="no-referrer" style:object-fit={fit} onerror={()=>failed=true}/>
    {:else}
        <span class="regal-photo-unavailable" aria-label="Фото недоступно">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="16" rx="3"/><circle cx="9" cy="9" r="1.5"/><path d="m4 17 5-5 3 3 3-4 5 6"/></svg>
        </span>
    {/if}
{/key}
<style>
    img{display:block;width:100%;height:100%;min-width:0;min-height:0;object-position:center;background:#101012;}
    .regal-photo-unavailable{display:grid;place-items:center;width:100%;height:100%;min-height:0;background:#1c1c1e;color:#727278;}
    .regal-photo-unavailable svg{width:24%;height:auto;max-height:42%;max-width:48px;}
</style>
