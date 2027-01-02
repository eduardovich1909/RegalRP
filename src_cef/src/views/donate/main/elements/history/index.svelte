<script context="module">
    let nextConsumer=0;
    function token(){nextConsumer=nextConsumer>=2147483647?1:nextConsumer+1;return nextConsumer;}
</script>
<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {onMount,onDestroy} from 'svelte';
    import {charUUID} from 'store/chars';
    import {accountRedbucks} from 'store/account';
    import {executeClient} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import './history.css';
    const directions=[{direction:1,title:'Пополнения',sum:'Зачислено'},{direction:-1,title:'Расходы',sum:'Списано'}];
    const blank=()=>({query:'',rows:[],next:null,state:'idle',consumer:0,append:false});
    let panels={1:blank(),'-1':blank()},actor=null,mounted=false,dead=false,lastBalance=null,refreshTimer,savedBalance=null;
    const scrolls={},timers={},queries={};
    const amount=n=>new Intl.NumberFormat('ru-RU').format(n);
    function setPanel(direction,patch){panels={...panels,[direction]:{...panels[direction],...patch}};}
    function request(direction,append=false,keep=false){
        const p=panels[direction];if(dead||!mounted||actor!==$charUUID||!Number.isSafeInteger(actor)||actor<=0||append&&(!p.next||p.state==='pending'))return;
        clearTimeout(timers[direction]);clearTimeout(queries[direction]);
        const consumer=token(),cursor=append?p.next:'';
        setPanel(direction,{consumer,append,state:'pending',...((append||keep)?{}:{rows:[],next:null})});
        // State is set before dispatch: a prewarmed native reply may be synchronous.
        timers[direction]=setTimeout(()=>{if(!dead&&panels[direction].consumer===consumer&&panels[direction].state==='pending')setPanel(direction,{state:'error'});},10000);
        executeClient('client.regal.rbHistory.load',actor,direction,p.query.trim(),cursor,consumer);
    }
    function query(direction,event){
        const value=event.currentTarget.value.slice(0,64);
        if(value===panels[direction].query)return;
        clearTimeout(timers[direction]);clearTimeout(queries[direction]);
        // Invalidate immediately, even during debounce, so no old query can win.
        setPanel(direction,{query:value,consumer:0,rows:[],next:null,state:'idle'});
        if(scrolls[direction])scrolls[direction].scrollTop=0;
        queries[direction]=setTimeout(()=>request(direction),550);
    }
    function response(resultActor,direction,consumer,state,page){
        if(dead||resultActor!==actor||actor!==$charUUID||![1,-1].includes(direction)||consumer!==panels[direction].consumer)return;
        clearTimeout(timers[direction]);const p=panels[direction];
        if(state!=='ready'||!page||!Number.isSafeInteger(page.Balance)||!Array.isArray(page.Rows)){setPanel(direction,{state:'error'});return;}
        savedBalance=page.Balance;
        const known=new Set(p.append?p.rows.map(r=>r.Id):[]),fresh=page.Rows.filter(r=>!known.has(r.Id));
        setPanel(direction,{state:'ready',rows:p.append?[...p.rows,...fresh]:fresh,next:page.Next,append:false});
    }
    function scrolled(direction,event){const el=event.currentTarget,p=panels[direction];if(p.state==='ready'&&p.next&&el.scrollHeight-el.scrollTop-el.clientHeight<100)request(direction,true);}
    function reset(next){
        for(const direction of [1,-1]){clearTimeout(timers[direction]);clearTimeout(queries[direction]);}
        clearTimeout(refreshTimer);lastBalance=$accountRedbucks;savedBalance=null;
        executeClient('client.regal.rbHistory.close');actor=next;panels={1:blank(),'-1':blank()};
        for(const direction of [1,-1])request(direction);
    }
    addListernEvent('regal.rbHistory.result',response);
    $: if(mounted&&actor!==$charUUID)reset($charUUID);
    // Legacy writes may reach storage on the periodic balance worker; wait
    // briefly after a balance notification rather than fabricating a row.
    $: if(mounted&&actor===$charUUID&&lastBalance!==$accountRedbucks){
        lastBalance=$accountRedbucks;clearTimeout(refreshTimer);
        refreshTimer=setTimeout(()=>{if(!dead)for(const d of [1,-1])if(panels[d].state==='ready'&&!panels[d].append)request(d,false,true);},2000);
    }
    onMount(()=>{mounted=true;reset($charUUID);});
    onDestroy(()=>{dead=true;clearTimeout(refreshTimer);for(const direction of [1,-1]){clearTimeout(timers[direction]);clearTimeout(queries[direction]);}executeClient('client.regal.rbHistory.close');});
</script>

<section class="regal-rb-history" aria-label="Детализация RC">
    <div class="regal-rb-toolbar"><p>История сохранённых операций с момента подключения детализации. Время МСК.</p>{#if savedBalance!==null}<span class="regal-rb-balance" title="Сохранённый баланс RC"><CurrencyIcon size="1.05em"/> {amount(savedBalance)} <b>RC</b></span>{/if}</div>
    <div class="regal-rb-grid">
        {#each directions as item (item.direction)}
            {@const direction=item.direction}
            {@const panel=panels[direction]}
            <section class="regal-rb-table" aria-label={item.title}>
                <header class="regal-rb-panel-head">
                    <h2>{item.title}</h2>
                    <label class="regal-rb-search"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.8" cy="10.8" r="6.4"/><path d="m16 16 4 4"/></svg><input aria-label={'Поиск: '+item.title.toLowerCase()} type="search" placeholder="Поиск" maxlength="64" value={panel.query} on:input={e=>query(direction,e)} /></label>
                </header>
                <div class="regal-rb-scroll" role="region" aria-label={'История: '+item.title.toLowerCase()} tabindex="0" bind:this={scrolls[direction]} on:scroll={e=>scrolled(direction,e)}>
                    <table>
                        <thead><tr><th scope="col">Дата и время <span aria-hidden="true">⌄</span></th><th scope="col">{item.sum}</th><th scope="col">Комментарий</th></tr></thead>
                        <tbody>
                        {#each panel.rows as row (row.Id)}
                            <tr><td class="regal-rb-date">{row.Date}</td><td class:credit={direction===1} class:debit={direction===-1} class="regal-rb-sum"><span>{direction===1?'+':'−'}{amount(row.Amount)}</span> <small>RC</small></td><td class="regal-rb-reason">{row.Reason}</td></tr>
                        {/each}
                        </tbody>
                    </table>
                    {#if panel.state==='ready'&&panel.rows.length===0}<div class="regal-rb-empty">{panel.query?'Ничего не найдено':'Нет сохранённых операций'}</div>{/if}
                    {#if panel.state==='error'}<div class="regal-rb-empty">История недоступна <button type="button" on:click={()=>request(direction,panel.append)}>Повторить</button></div>{/if}
                    {#if panel.next&&panel.state==='ready'}<button type="button" class="regal-rb-more" on:click={()=>request(direction,true)}>Показать ещё</button>{/if}
                </div>
            </section>
        {/each}
    </div>
</section>
