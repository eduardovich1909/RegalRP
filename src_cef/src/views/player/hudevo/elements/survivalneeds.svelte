<script>
    import { charSurvivalNeeds } from 'store/chars';
    import hungerIcon from '../images/regal-hunger.svg';
    import thirstIcon from '../images/regal-thirst.svg';
    import '@/views/assets/fonts/regal-inter/font.sass';
    const needs=[
        {key:'thirst',label:'Жажда',hint:'Нужно выпить воды.',icon:thirstIcon},
        {key:'hunger',label:'Голод',hint:'Нужно поесть.',icon:hungerIcon}
    ];
    $: critical=$charSurvivalNeeds===null?[]:needs.filter(need=>$charSurvivalNeeds[need.key]===0);
</script>
{#if critical.length}
    <div class="survival-needs" role="status" aria-label="Критические потребности">
        {#each critical as need (need.key)}
            <div class={'need '+need.key} data-need={need.key} aria-label={`${need.label}: 0%`} title={need.hint}>
                <img src={need.icon} alt="" />
                <div class="need-tooltip" aria-hidden="true"><strong>{need.label}</strong><span>{need.hint}</span></div>
            </div>
        {/each}
    </div>
{/if}
<style>
    .survival-needs {display:flex;gap:8px;align-items:center;margin-bottom:8px;font-family:'Regal Inter',Inter,Arial,sans-serif;}
    .need {position:relative;width:28px;height:28px;display:grid;place-items:center;box-sizing:border-box;border:1px solid;border-radius:4px;}
    .need img {width:18px;height:18px;display:block;}
    .thirst {background:rgba(85,158,235,.26);border-color:rgba(85,158,235,.65);}
    .hunger {background:rgba(230,182,75,.26);border-color:rgba(230,182,75,.65);}
    .need-tooltip {display:none;position:absolute;bottom:calc(100% + 8px);left:0;min-width:184px;padding:8px 12px;border-radius:4px;background:rgba(3,4,5,.78);color:#f5f7fa;white-space:nowrap;z-index:5;font-size:12px;line-height:1.45;}
    .need-tooltip strong {display:block;font-size:14px;}
    .need:hover .need-tooltip {display:block;}
</style>
