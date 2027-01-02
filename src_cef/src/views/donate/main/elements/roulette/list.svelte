<script>
    import {executeClientAsync} from 'api/rage';
    import {selectCase} from './state.js';
    import {accountUnique} from 'store/account';
    import {dedupeCases,casePriceLabel} from '../../assets/store-presentation.mjs';
    import CaseSymbol from './case-symbol.svelte';
    export let SetView;
    let cases=[],loaded=false;
    executeClientAsync('donate.roulette.getList').then(result=>{
        try{const data=typeof result==='string'?JSON.parse(result):null;cases=dedupeCases(data?.caseData);loaded=true;}catch{loaded=true;}
    });
    function open(item){selectCase.set(item.index);SetView('Roulette');}
</script>
{#if loaded}
    <section class="regal-cases-grid" aria-label="Кейсы">
        {#each cases as item (item.index)}
            <button type="button" class="regal-case-card" onclick={()=>open(item)}>
                <div class="regal-case-art"><CaseSymbol image={item.image}/></div>
                <strong>{item.name}</strong>
                <span class="regal-case-price">{casePriceLabel(item,$accountUnique)}</span>
            </button>
        {/each}
    </section>
{/if}
<style>
.regal-cases-grid{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px;align-items:stretch;min-width:0}
.regal-case-card{display:flex;flex-direction:column;align-items:center;justify-content:flex-end;gap:7px;text-align:center;background:#070707;border:1px solid #1a1a1c;border-radius:8px;color:white;padding:12px 9px 16px;font:inherit;min-width:0;cursor:pointer;position:relative;overflow:hidden;transition:background .14s,border-color .14s}
.regal-case-card:hover,.regal-case-card:focus-visible{border-color:#47474b;background:#111113;outline:none}
.regal-case-art{height:clamp(142px,17.8vh,194px);width:100%;display:block;min-width:0;overflow:hidden}
.regal-case-card strong{font-size:13px;line-height:1.3;min-height:34px;display:grid;place-items:center;overflow-wrap:anywhere}
.regal-case-price{font-size:14px;line-height:1.2;font-weight:650;color:#f0f0f2;white-space:nowrap}
@media(max-width:1400px){.regal-cases-grid{grid-template-columns:repeat(4,minmax(0,1fr))}.regal-case-art{height:clamp(118px,14vh,150px)}.regal-case-card strong{font-size:12px}}
@media(max-width:1000px){.regal-cases-grid{grid-template-columns:repeat(3,minmax(0,1fr))}}
</style>
