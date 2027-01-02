<script>
    export let title='';
    export let illustration=null;
</script>
<div class="regal-purchase-dialog" role="dialog" aria-label={title} on:mouseenter on:mouseleave on:click|stopPropagation={()=>{}}>
    {#if illustration}<img class="regal-purchase-art" src={illustration} alt="" draggable="false"/>{/if}
    <div class="regal-purchase-body">
        <h2>{title}</h2>
        <slot/>
    </div>
</div>
