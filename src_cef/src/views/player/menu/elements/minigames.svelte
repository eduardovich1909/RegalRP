<script>
    import Sapper from '@/views/donate/sapper/index.svelte';
    import banner from '@/views/donate/sapper/images/regal-sapper-banner.webp';
    let active=false;
</script>
{#if active}
    <Sapper onBack={()=>active=false}/>
{:else}
    <div class="regal-minigames-grid">
        <button type="button" class="regal-minigames-card regal-minigames-entry" onclick={()=>active=true}>
            <img src={banner} alt="" draggable="false"/>
            <strong>Сапёр</strong><span>Играть</span>
        </button>
    </div>
{/if}
<style>
    .regal-minigames-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,290px));gap:16px}
    .regal-minigames-card{font:inherit;padding:0;border:1px solid #424247;border-radius:9px;overflow:hidden;background:#18181b;color:white;cursor:pointer;display:grid;gap:12px;text-align:left;transition:background .15s}
    .regal-minigames-card:hover{background:#29292d}.regal-minigames-card img{width:100%;height:140px;object-fit:cover;pointer-events:none}.regal-minigames-card strong,.regal-minigames-card span{padding:0 16px}.regal-minigames-card span{margin-bottom:14px;color:#d5d5d8}
</style>
