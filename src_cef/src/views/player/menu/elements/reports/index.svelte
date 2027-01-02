<script>
    import {onMount,onDestroy} from 'svelte';
    import {executeClient} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {charUUID} from 'store/chars';
    import './reports.css';
    let snapshot=null,question='',answer='',selected=null,tab='own',mounted=false,requestedActor=null;
    $: own=snapshot?.actor===$charUUID?snapshot.own||[]:[];
    $: staff=snapshot?.actor===$charUUID&&snapshot.staff===true;
    $: queue=staff?snapshot.queue||[]:[];
    $: report=queue.find(r=>r.id===selected);
    $: if(question&&own.some(r=>!r.closed&&r.question===question.trim()))question='';
    $: if(!staff&&tab==='staff'){tab='own';selected=null;answer='';}
    $: if(mounted&&requestedActor!==$charUUID){requestedActor=$charUUID;snapshot=null;selected=null;question='';answer='';executeClient('client.regal.reports.close');executeClient('client.regal.reports.load');}
    addListernEvent('regal.reports.result',raw=>{
        try{const value=JSON.parse(raw);snapshot=value.state==='ready'&&value.actor===$charUUID?value:null;}catch{snapshot=null;}
    });
    onMount(()=>{mounted=true;requestedActor=$charUUID;executeClient('client.regal.reports.load');});
    onDestroy(()=>executeClient('client.regal.reports.close'));
    function create(){if(question.trim().length<6||question.length>150)return;executeClient('client.regal.reports.create',question.trim());}
    function action(kind){if(!staff||!report)return;executeClient('client.regal.reports.action',report.id,kind,kind==='reply'?answer.trim():'');}
    function select(id){selected=id;answer='';}
</script>
<section class="regal-reports" aria-label="Репорты">
    <nav><button class:active={tab==='own'} on:click={()=>tab='own'}>Мои обращения</button>{#if staff}<button class:active={tab==='staff'} on:click={()=>tab='staff'}>Очередь репортов</button>{/if}</nav>
    {#if tab==='own'}
        <div class="regal-report-card">
            <h2>Новое обращение</h2>
            <textarea aria-label="Вопрос администрации" placeholder="Опишите ситуацию" maxlength="150" bind:value={question}></textarea>
            <div class="regal-report-formfoot"><small>{question.length}/150</small><button disabled={!snapshot||own.some(r=>!r.closed)||question.trim().length<6} on:click={create}>Отправить</button></div>
        </div>
        {#if !snapshot}<p>Не удалось получить обращения. <button on:click={()=>executeClient('client.regal.reports.load')}>Повторить</button></p>
        {:else if own.length===0}<p>У вас нет обращений.</p>{/if}
        {#each own as r (r.id)}
            <article class="regal-report-card"><header><strong>#{r.id}</strong><span>{r.closed?'Закрыт':'Ожидает ответа'}</span><time>{r.opened.replace('T',' ')}</time></header><p>{r.question}</p>{#if r.closed&&r.answer}<div class="regal-report-answer"><strong>{r.respondent||'Администрация'}</strong><p>{r.answer}</p></div>{/if}</article>
        {/each}
    {:else if staff}
        <div class="regal-report-split">
            <div class="regal-report-list">
                {#if queue.length===0}<p>Нет открытых обращений.</p>{/if}
                {#each queue as r (r.id)}
                    <button class="regal-report-row" class:active={selected===r.id} on:click={()=>select(r.id)}><header><strong>#{r.id} · {r.author}</strong><small>{r.claimed?(r.mine?'У вас':'В работе'):'Новый'}</small></header><p>{r.question}</p><time>{r.opened.replace('T',' ')}</time></button>
                {/each}
            </div>
            {#if report}
            <article class="regal-report-card regal-report-detail"><header><strong>#{report.id} · {report.author}</strong><time>{report.opened.replace('T',' ')}</time></header><p>{report.question}</p>
                {#if report.claimed}<p>В работе: {report.owner}</p>{/if}
                {#if !report.claimed}<button on:click={()=>action('claim')}>Взять</button>
                {:else if report.mine}<div class="regal-report-actions"><button on:click={()=>action('release')}>Вернуть</button>{#if report.teleport}<button on:click={()=>action('tp')}>Телепорт</button>{/if}{#if report.spectate}<button on:click={()=>action('sp')}>Наблюдать</button>{/if}</div><textarea aria-label="Ответ игроку" placeholder="Ответ игроку" maxlength="299" bind:value={answer}></textarea><button disabled={!answer.trim()} on:click={()=>action('reply')}>Ответить и закрыть</button>{/if}
            </article>
            {/if}
        </div>
    {/if}
</section>
