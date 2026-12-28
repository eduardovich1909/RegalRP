<script>
    export let title;
    export let isEnterAnim;
    export let use;
    export let isFavorite;
    export let isBind = false;
    export let onDell;
    export let addFavorite;
    export let dellFavorite;
    export let onPlayAnimation;

    let currentTime;
    let duration;
    
    $: {
        if (isEnterAnim) {
            currentTime = 0;
            duration = 0;            
        }
    }
</script>

<div class="animations__grid_element" class:isBind={isBind} on:mousedown on:mouseenter on:mouseleave on:mouseup={() => { if (onPlayAnimation) onPlayAnimation(use) }}>
    {#if isEnterAnim}
    {#if use.length > 1 && window.regalAssets.has(`animations/${use}.webm`)}
    <video class="animations__element_img"
        src={window.regalAssets.media(document.cloud + `animations/${use}.webm`)}
        loop={true}
        autoplay={true}
        name="media"
        volume={0}
        bind:currentTime={currentTime}
        bind:duration={duration}>
        <track kind="captions">
    </video>
    {:else if use.length > 1}
    <div class="animations__element_preview" aria-label="Предпросмотр недоступен"></div>
    {/if}
    {#if duration > 0}
    <div class="animations__progress">
        <div class="animations__progress_current" style="width: {currentTime * 100 / duration}%"></div>
    </div>
    {/if}
    {#if !isBind}
        {#if isFavorite}
        <div class="animationsicon-star animations__element_star active" on:click={(e) => dellFavorite(e, use)}></div>
        {:else}
        <div class="animationsicon-star animations__element_star" on:click={(e) => addFavorite(e, use)}></div>
        {/if}
    {:else}
    <div class="animations__dell" on:click={() => onDell(use)}>
        Удалить
    </div>
    {/if}
    {:else}
    {#if use.length > 1}
    <div class="animations__element_preview"></div>
    {/if}
    {#if !isBind}
        {#if isFavorite}
        <div class="animationsicon-star animations__element_star active" on:click={(e) => dellFavorite(e, use)}></div>
        {:else}
        <div class="animationsicon-star animations__element_star" on:click={(e) => addFavorite(e, use)}></div>
        {/if}
    <div class="animations__element_title">{title}</div>
    {/if}
    {/if}
</div>
