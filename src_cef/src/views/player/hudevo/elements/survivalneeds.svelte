<script>
    import { charSurvivalNeeds } from 'store/chars'
</script>
{#if $charSurvivalNeeds !== null}
    <div class="survival-needs" aria-label="Потребности">
        {#each [{label:'Сытость', value:$charSurvivalNeeds.hunger}, {label:'Вода', value:$charSurvivalNeeds.thirst}] as need}
            <div class="need" role="progressbar" aria-label={need.label} aria-valuemin={0} aria-valuemax={100} aria-valuenow={need.value}>
                <span>{need.label}</span><strong class={need.value === 0 ? 'depleted' : ''}>{need.value}%</strong>
            </div>
        {/each}
    </div>
{/if}
<style>
    .survival-needs {display:flex;gap:12px;align-items:center;color:#fff;font-size:12px;text-shadow:0 1px 3px #000;}
    .need {display:flex;gap:4px;align-items:center;}
    .depleted {color:#ff8585;}
</style>
