<script>
    import glyph from '@/views/assets/brand/currency/platinum-glyph.svg';
    import art from '@/views/assets/brand/currency/platinum-coin.png';
    // Visual only. Never use the presentation name/symbol for economy decisions.
    let {variant='coin',size='1em',label='',class:className='',kind=undefined}=$props();
    let failed=$state(false);
</script>
{#if !failed}
    <img class="regal-currency-icon regal-currency-art {variant==='art'?'':'regal-currency-compact'} {className}" data-currency-icon={variant==='art'?'art':'coin'} data-kind={kind} src={art} alt={label} aria-hidden={!label} draggable="false" style:--coin-size={size} onerror={()=>failed=true}/>
{:else}
    <span class="regal-currency-icon regal-currency-glyph {className}" data-currency-icon="glyph" data-kind={kind} role={label?'img':undefined} aria-label={label||undefined} aria-hidden={!label} style:--coin-size={size} style:--coin-glyph={'url("'+glyph+'")'}></span>
{/if}
<style>
    .regal-currency-icon{display:inline-block;flex:none;width:var(--coin-size);height:var(--coin-size);vertical-align:-.12em;box-sizing:border-box}
    .regal-currency-art{object-fit:contain;user-select:none;pointer-events:none}
    /* The real approved coin is used for compact amounts as well as reward art. */
    .regal-currency-compact{width:max(16px,var(--coin-size));height:max(16px,var(--coin-size));margin-inline-end:.24em;filter:drop-shadow(0 1px 1px rgba(0,0,0,.42))}
    /* Keep a legible monochrome fallback only for an unexpectedly unavailable PNG. */
    .regal-currency-glyph{margin-inline-end:.24em;background:currentColor;mask:var(--coin-glyph) center / contain no-repeat;-webkit-mask:var(--coin-glyph) center / contain no-repeat}
</style>
