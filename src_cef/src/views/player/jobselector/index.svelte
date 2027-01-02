<script>
    import { translateText } from 'lang';
    import { executeClient } from 'api/rage';
    import { charLVL, charWorkID } from 'store/chars';
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import { jobLevels,jobState } from './state.mjs';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './assets/css/main.css';
    // Original game character/work-vehicle renders, clipped in CSS to remove
    // the old decorative cross; other vehicles use the existing inventory art.
    import electrician from './assets/images/electro.svg';
    import postal from './assets/images/pochta.svg';
    import mechanic from './assets/images/mechanic.svg';
    import truck from './assets/images/truck.svg';
    // These eight backgrounds are original GTA work-location photos already
    // packaged for the in-game job help pages, not generated illustrations.
    import electricalRoom from '../help/images/electric2.jpg';
    import park from '../help/images/gazon2.jpg';
    import postOffice from '../help/images/post.jpg';
    import taxiDepot from '../help/images/taxi3.jpg';
    import busTerminal from '../help/images/bus2.jpg';
    import workshop from '../help/images/mech.jpg';
    import freightYard from '../help/images/daln.jpg';
    import armoredDepot from '../help/images/inkas2.jpg';

    export let viewData;
    const vehicle = model => document.cloud + 'inventoryItems/vehicle/' + model + '.png';

    // Payment descriptions reflect the current server's calculation, not
    // hardcoded historical help-page amounts (Jobs/* and Taxi/Orders/Repository).
    const list = [
        {name:translateText('player','Электрик'),jobid:1,image:electrician,art:'electrician',scene:electricalRoom,tint:'242,184,87',desc:'Обслуживать электрооборудование на точках.',pay:'За каждую точку'},
        {name:translateText('player','Газонокосильщик'),jobid:5,image:vehicle('mower'),scene:park,tint:'92,171,81',desc:'Косить газоны по заданному маршруту.',pay:'За каждую точку'},
        {name:translateText('player','Почтальон'),jobid:2,image:postal,art:'postal',scene:postOffice,tint:'232,159,70',desc:'Развозить посылки по адресам.',pay:'За доставку, по расстоянию',license:'B'},
        {name:translateText('player','Таксист'),jobid:3,image:vehicle('taxi'),scene:taxiDepot,tint:'245,199,90',desc:'Принимать заказы и возить пассажиров.',pay:'За пройденное расстояние',license:'B'},
        {name:translateText('player','Водитель автобуса'),jobid:4,image:vehicle('bus'),scene:busTerminal,tint:'208,105,84',desc:'Следовать маршруту и останавливаться на остановках.',pay:'За точку, по маршруту',license:'C'},
        {name:translateText('player','Автомеханик'),jobid:8,image:mechanic,art:'mechanic',scene:workshop,tint:'220,132,70',desc:'Ремонтировать и заправлять транспорт игроков.',pay:'За подтверждённую услугу',license:'B'},
        {name:translateText('player','Дальнобойщик'),jobid:6,image:truck,art:'truck',scene:freightYard,tint:'88,157,210',desc:'Доставлять партии товаров предприятиям.',pay:'За заказ, по товару и объёму',license:'C'},
        {name:translateText('player','Инкассатор'),jobid:7,image:vehicle('stockade'),scene:armoredDepot,tint:'94,185,137',desc:'Развозить денежные сумки по банкоматам.',pay:'За доставку, по расстоянию',license:'C'}
    ];
    $: levels=jobLevels(viewData);
    $: cards=list.map(job=>({...job,...jobState(levels,job.jobid,$charLVL,$charWorkID)}));
    function selectJob(id){
        // Re-evaluate the exact current data, not the presentation of a stale card.
        const state=jobState(levels,id,$charLVL,$charWorkID);
        if(state.action!==null)executeClient('selectJob',state.action);
    }
    const closeJobMenu=()=>executeClient('closeJobMenu');
</script>

<div class="regal-jobselector" id="regal-jobselector">
    <section class="regal-job-panel" role="dialog" aria-modal="true" aria-label={translateText('player','Устроиться на работу')}>
        <header class="regal-job-header">
            <h1>{translateText('player','Устроиться на работу')}</h1>
            <button type="button" class="regal-job-close" data-keyboard-control aria-label="Закрыть" onclick={closeJobMenu} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><kbd>ESC</kbd><span aria-hidden="true">×</span></button>
        </header>
        <div class="regal-job-grid">
            {#each cards as job (job.jobid)}
                <article class="regal-job-card" class:locked={!job.eligible} data-job-id={job.jobid}>
                    <div class="regal-job-art" style={'--job-tint:'+job.tint}>
                        <img src={job.scene} alt="" class="regal-job-environment"/>
                        <img src={job.image} alt="" class={'regal-job-subject '+(job.art || 'vehicle')}/>
                        {#if job.current}<span class="regal-job-current"><span aria-hidden="true"></span>Текущая работа</span>{/if}
                    </div>
                    <div class="regal-job-body">
                        <h2>{job.name}</h2>
                        <p class="regal-job-duty">{job.desc}</p>
                        <div class="regal-job-pay" aria-label={'Оплата: '+job.pay} title={'Оплата: '+job.pay}>
                            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><rect x="2.5" y="5.5" width="19" height="13" rx="2"/><circle cx="12" cy="12" r="2.6"/><path d="M6.5 10v4m11-4v4"/></svg>
                            <strong>{job.pay}</strong>
                        </div>
                        <div class="regal-job-footer">
                        <div class="regal-job-meta">
                            <span>{job.minimum===null?'Уровень —':`Уровень ${job.minimum}`}</span>
                            {#if job.license}<span>Права {job.license}</span>{/if}
                            {#if job.eligible&&!job.current}<span class="regal-job-available" title="Требование по уровню выполнено"><i aria-hidden="true"></i></span>{/if}
                            {#if !job.eligible}<svg class="regal-job-lock" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/></svg>{/if}
                        </div>
                        <button type="button" class="regal-job-action" class:leave={job.current&&job.eligible} disabled={!job.eligible} aria-label={`${!job.eligible?'Недоступно':job.current?translateText('player','Уволиться'):translateText('player','Устроиться')}: ${job.name}`} data-keyboard-control onclick={()=>selectJob(job.jobid)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>
                            {!job.eligible?'Недоступно':job.current?translateText('player','Уволиться'):translateText('player','Устроиться')}
                        </button>
                        </div>
                    </div>
                </article>
            {/each}
        </div>
    </section>
</div>
