<script>
    let {name,isRL=false}=$props();
</script>
<span class="regal-vehicle-title" title={name+(isRL?' · RL':'')}><span class="regal-vehicle-name">{name}</span>{#if isRL}<span class="regal-rl">RL</span>{/if}</span>
<style>
    .regal-vehicle-title{display:inline-flex!important;align-items:flex-start;gap:.35em;min-width:0;max-width:100%;vertical-align:baseline;line-height:inherit;font-size:inherit!important}
    .regal-vehicle-title>.regal-vehicle-name{display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;min-width:0;overflow:hidden;overflow-wrap:anywhere;white-space:normal;font-size:inherit!important;line-height:inherit}
    .regal-vehicle-title>.regal-rl{font-size:max(10px,.64em)!important;line-height:1.3;font-weight:700;color:#fff;border:1px solid #5b5b5f;border-radius:3px;padding:1px 5px;margin-top:.14em;box-sizing:border-box;flex:0 0 auto;white-space:nowrap;letter-spacing:0;background:transparent}
</style>
