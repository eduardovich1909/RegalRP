<script>
    import './regal.css';
    import { executeClient } from 'api/rage';
    import { translateText } from 'lang';
    export let popupData;
    const actions = [
        {callback: 1, title:'Подождать', duration:'5 мин', icon:'clock', detail:'Остаться на месте'},
        {callback: 2, title:'Вызвать EMS', duration:'10 мин', icon:'medical', detail:'Дождаться медиков'},
        {callback: 3, title:'В больницу', duration:'1 мин', icon:'hospital', detail:'Отправиться в больницу'}
    ];
</script>
<div id="popup__death" class="regal-unconscious" role="dialog" aria-label="Вы без сознания">
    <section class="regal-unconscious-panel">
        <div class="regal-unconscious-icon"><svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M3 25h9l5-12 8 24 6-16 4 4h10"/></svg></div>
        <div class="regal-unconscious-status"><span></span>Критическое состояние</div>
        <h1>{translateText('popups','Вы без сознания')}</h1>
        <p class="regal-unconscious-description">{@html popupData?.text || ''}</p>
        <div class="regal-unconscious-actions">
            {#each actions as action}
                <button type="button" class="regal-unconscious-action" class:primary={action.callback===2} on:click={()=>executeClient('client:OnHospitalDialogCallback',action.callback)}>
                    <span class="regal-unconscious-action-icon">
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">
                        {#if action.icon==='clock'}<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>
                        {:else if action.icon==='medical'}<rect x="4" y="6" width="16" height="14" rx="3"/><path d="M9 6V3h6v3m-3 4v6m-3-3h6"/>
                        {:else}<path d="M4 21V6h16v15M2 21h20M9 21v-5h6v5m-6-10h6m-3-3v6"/>{/if}
                        </svg>
                    </span>
                    <strong>{action.title}</strong><small>{action.detail}</small><span class="regal-unconscious-time">{action.duration}</span>
                </button>
            {/each}
        </div>
    </section>
</div>
