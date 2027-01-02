<script>
    import {executeClientAsync} from 'api/rage';
    import {selectCase} from './state.js';
    import {accountUnique} from 'store/account';
    import {dedupeCases,caseLabel} from '../../assets/store-presentation.mjs';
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
                <strong>{item.name}</strong><span class="regal-case-desc">{item.desc||''}</span>
                <span class="regal-case-price">{caseLabel(item,$accountUnique)}</span>
            </button>
        {/each}
    </section>
{/if}
<style>
.regal-cases-grid{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:12px}
.regal-case-card{display:flex;flex-direction:column;align-items:stretch;gap:7px;text-align:left;background:#19191c;border:1px solid #39393e;border-radius:8px;color:white;padding:12px;font:inherit;min-width:0;cursor:pointer}
.regal-case-card:hover{border-color:#77777e;background:#242428}
.regal-case-art{height:100px;background:radial-gradient(ellipse at center,#3a414c,#19191c 75%);display:grid;place-items:center;border-radius:5px;color:#d9e5f6}
.regal-case-art :global(svg){height:76px;width:76px}
.regal-case-card strong{font-size:15px}.regal-case-desc{min-height:36px;color:#aaa;font-size:12px;overflow-wrap:anywhere;flex:1}.regal-case-price{font-size:13px;font-weight:650;text-align:center;background:#e8e8ea;color:#171719;padding:8px;border-radius:5px}
@media(max-width:1400px){.regal-cases-grid{grid-template-columns:repeat(3,minmax(0,1fr))}}
</style>
