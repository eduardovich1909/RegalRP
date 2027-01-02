<script>
    import {onMount,onDestroy} from 'svelte';
    import {executeClient,executeClientAsync} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {charUUID} from 'store/chars';
    import {parseSnapshot} from 'api/regal-f2-battlepass.mjs';
    import Reward from './reward.svelte';
    import './regal.css';
    const unavailable=()=>({state:'error',scope:null,data:null,columns:[]});
    let snapshot=$state(unavailable());
    let generation=0, readVersion=0, destroyed=false, timeout, refresh;
    let pending=$state(false), claimable=$state(false), claiming=$state(null), feedback=$state('');
    let expectedActor=null, unsubscribeActor;
    let selected=$state('rewards'), taskPeriod=$state('day'), rail=$state(),dragging=$state(false);
    let artStart=$state(0),artEnd=$state(14);
    function updateArtWindow(){
        if(!rail)return;
        const first=rail.querySelector('.regal-bp-column');if(!first)return;
        const width=first.getBoundingClientRect().width+8;if(width<=0)return;
        artStart=Math.max(0,Math.floor(rail.scrollLeft/width)-2);
        artEnd=Math.ceil((rail.scrollLeft+rail.clientWidth)/width)+3;
    }
    function railResize(node){const observer=new ResizeObserver(updateArtWindow);observer.observe(node);return ()=>observer.disconnect();}
    let pointerId=null,startX=0,startScroll=0;
    function awaitResult(seq){
        clearTimeout(timeout);
        timeout=setTimeout(()=>{if(!destroyed&&seq===generation&&pending){generation++;pending=false;claimable=false;claiming=null;executeClient('client.battlepass.f2.cancel');snapshot=unavailable();}},10000);
    }
    function load(actor=$charUUID, keep=false){
        const seq=++generation;expectedActor=actor;pending=true;claimable=false;claiming=null;if(!keep)feedback='';
        if(!keep||snapshot.scope!==actor||snapshot.state!=='ready')snapshot=unavailable();
        if(!Number.isSafeInteger(actor)||actor<=0){pending=false;clearTimeout(timeout);return;}
        awaitResult(seq);
        executeClient('client.battlepass.f2.load',actor);
        // Read the native cache immediately, without waiting for a remote response.
        read();
    }
    async function read(){
        const seq=generation, version=++readVersion, actor=expectedActor;
        try{
            const raw=await executeClientAsync('battlepass.f2.snapshot');
            if(destroyed||seq!==generation||version!==readVersion||actor!==$charUUID)return;
            const value=typeof raw==='string'?JSON.parse(raw):raw;
            const next=parseSnapshot(value,actor);
            const busy=value?.busy===true;
            snapshot=next.state==='loading'?unavailable():next;
            pending=busy;claimable=next.state==='ready'&&value?.claimable===true&&!busy;
            if(!busy){
                if(claiming){feedback=next.state==='ready'?
                    value.outcome==='applied'?'Награда получена':value.outcome==='already'?'Награда уже получена':'Не удалось получить награду':
                    'Не удалось подтвердить получение. Обновите данные.';}
                claiming=null;clearTimeout(timeout);
            }
        }catch{if(!destroyed&&seq===generation&&version===readVersion){pending=false;claimable=false;claiming=null;clearTimeout(timeout);snapshot=unavailable();}}
    }
    function claim(reward,premium){
        const actor=$charUUID;
        if(pending||!claimable||snapshot.state!=='ready'||snapshot.scope!==actor||!data||!reward||
            reward.Claimed||reward.Type<0||reward.Id>=data.Level||premium&&!data.IsPremium)return;
        const seq=++generation;pending=true;claimable=false;claiming={id:reward.Id,premium};feedback='';
        awaitResult(seq);
        executeClient('client.battlepass.f2.claim',actor,data.Season,reward.Id,premium);
    }
    // Synchronous store subscription prevents even a same-actor switch-back
    // from briefly rendering a previous character's snapshot after remount.
    let data=$derived(snapshot.data);
    addListernEvent('battlePassF2Snapshot',read);
    onMount(()=>{
        unsubscribeActor=charUUID.subscribe(actor=>{
            if(actor===expectedActor)return;
            selected='rewards';taskPeriod='day';artStart=0;artEnd=14;
            executeClient('client.battlepass.f2.cancel');load(actor);
        });
        refresh=setInterval(()=>{if(!pending&&expectedActor===$charUUID)load($charUUID,true);},30000);
    });
    onDestroy(()=>{destroyed=true;generation++;unsubscribeActor?.();clearTimeout(timeout);clearInterval(refresh);executeClient('client.battlepass.f2.cancel');});
    function wheel(event){
        if(!rail||!event.deltaY||Math.abs(event.deltaX)>Math.abs(event.deltaY))return;
        const max=rail.scrollWidth-rail.clientWidth;
        const delta=event.deltaY*(event.deltaMode===1?16:event.deltaMode===2?rail.clientWidth:1);
        if((delta>0&&rail.scrollLeft<max-1)||(delta<0&&rail.scrollLeft>0)){event.preventDefault();rail.scrollLeft+=delta;}
    }
    function wheelAttachment(node){node.addEventListener('wheel',wheel,{passive:false});return ()=>node.removeEventListener('wheel',wheel);}
    function railKeys(event){if(rail&&['ArrowLeft','ArrowRight'].includes(event.key)){event.preventDefault();rail.scrollLeft+=(event.key==='ArrowRight'?1:-1)*rail.clientWidth*.3;}}
    function dragStart(event){
        if(event.pointerType!=='mouse'||event.button!==0||!rail||event.target?.closest?.('button'))return;
        pointerId=event.pointerId;startX=event.clientX;startScroll=rail.scrollLeft;dragging=true;rail.setPointerCapture?.(pointerId);
    }
    function dragMove(event){if(dragging&&event.pointerId===pointerId&&rail)rail.scrollLeft=startScroll-(event.clientX-startX);}
    function dragEnd(event){if(event.pointerId!==pointerId)return;dragging=false;pointerId=null;}
    const formatMinutes=n=>`${Math.floor(n/60)} ч ${n%60} мин`;
    const availableRewards=rows=>rows.filter(r=>r.Type>=0);
    let totalRewards=$derived(data ? availableRewards([...data.Free,...data.Premium]).length : 0);
    let collectedRewards=$derived(data ? availableRewards([...data.Free,...data.Premium]).filter(r=>r.Claimed).length : 0);
    let selectedTasks=$derived(data ? (taskPeriod==='day'?data.Day:data.Week) : []);
    const taskPercent=task=>task.Done?100:task.MaxCount>0?Math.min(100,Math.floor(task.Count/task.MaxCount*100)):0;
    function goToLevel(){
        if(!rail||!data)return;
        const target=snapshot.columns.reduce((best,c)=>best===null||Math.abs(c.id-Math.max(0,data.Level-1))<Math.abs(best-Math.max(0,data.Level-1))?c.id:best,null);
        const node=target===null?null:rail.querySelector(`[data-level-id="${target}"]`);
        if(!node)return;
        rail.scrollLeft+=node.getBoundingClientRect().left-rail.getBoundingClientRect().left-4;
    }

</script>
<section class="regal-bp" aria-label="Боевой пропуск">
    {#if snapshot.state==='error'}<div class="regal-bp-empty" role="status"><strong>Не удалось загрузить боевой пропуск</strong><button type="button" disabled={pending} onclick={()=>load()}>Повторить</button></div>
    {:else if snapshot.state==='closed'}<div class="regal-bp-empty" role="status">Сезон завершён</div>
    {:else if data && snapshot.scope===$charUUID}
        <div class="regal-bp-ready" class:regal-bp-secondary={selected!=='rewards'}>
            <nav class="regal-bp-tabs" aria-label="Разделы боевого пропуска">
                <button type="button" class:active={selected==='rewards'} onclick={()=>selected='rewards'}>Награды</button>
                <button type="button" class:active={selected==='tasks'} onclick={()=>selected='tasks'}>Задания</button>
                <button type="button" class:active={selected==='missions'} onclick={()=>selected='missions'}>Сеть заданий</button>
            </nav>
            {#if selected==='rewards'}
                <header class="regal-bp-hero">
                    <div class="regal-bp-season">
                        <span class="regal-bp-season-tag"><i aria-hidden="true">✦</i><span>Сезон {data.Season}</span></span>
                        <div class="regal-bp-event-title"><strong>ЗИМНИЙ</strong><span>ПРОПУСК</span></div>
                        <div class="regal-bp-player-progress">
                            <div class="regal-bp-level-top"><strong>Уровень {data.Level}</strong><small>{data.Exp} / {data.MaxExp} BP XP</small></div>
                            <div class="regal-bp-level-progress" role="progressbar" aria-label="Опыт пропуска" aria-valuemin="0" aria-valuemax={data.MaxExp} aria-valuenow={Math.min(data.Exp,data.MaxExp)}><i style:width={Math.min(100,data.Exp/data.MaxExp*100)+'%'}></i></div>
                            <div class="regal-bp-bonus"><span>+{data.BonusExp} BP XP</span><small>До бонуса {formatMinutes(Math.max(0,data.BonusMinutes-data.Time))}</small></div>
                        </div>
                    </div>
                    <aside class="regal-bp-hero-aside">
                        <div class="regal-bp-status"><small>Получено наград</small><strong>{collectedRewards} <span>/ {totalRewards}</span></strong><div class="regal-bp-level-progress" role="progressbar" aria-label="Получено наград" aria-valuemin="0" aria-valuemax={Math.max(1,totalRewards)} aria-valuenow={collectedRewards}><i style:width={(totalRewards?collectedRewards/totalRewards*100:0)+'%'}></i></div></div>
                        <div class="regal-bp-status regal-bp-pass" class:premium={data.IsPremium}><i aria-hidden="true">✦</i><div><strong>{data.IsPremium?'Премиум':'Обычный'}</strong><small>Пропуск</small></div></div>
                    </aside>
                </header>
                <div class="regal-bp-tracks-head"><span>Награды по уровням</span><button type="button" class="regal-bp-locate" onclick={goToLevel}>Мой уровень</button></div>
                <div class="regal-bp-tracks">
                    <div class="regal-bp-track-labels"><div><span>Обычные</span></div><div class="regal-bp-track-axis"></div><div class="premium"><span>Премиум</span><i aria-hidden="true">✦</i></div></div>
                    <!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions (Scrollable rail requires keyboard and pointer access.) -->
                    <div class={"regal-bp-rail"+(dragging?" dragging":"")} bind:this={rail} tabindex="0" role="region" aria-label="Награды по уровням" {@attach wheelAttachment} {@attach railResize} onscroll={updateArtWindow} onkeydown={railKeys} onpointerdown={dragStart} onpointermove={dragMove} onpointerup={dragEnd} onpointercancel={dragEnd} onlostpointercapture={dragEnd}>
                        {#each snapshot.columns as column,index (column.id)}
                            <div class="regal-bp-column" data-level-id={column.id}>
                                <Reward reward={column.free} showArt={index>=artStart&&index<artEnd} reached={data.Level>column.id} busy={pending||!claimable} collecting={claiming?.id===column.id&&!claiming?.premium} onclaim={()=>claim(column.free,false)}/>
                                <div class="regal-bp-level" class:reached={data.Level>column.id} class:current={data.Level===column.id+1}><b>{column.id+1}</b></div>
                                <Reward reward={column.premium} showArt={index>=artStart&&index<artEnd} reached={data.Level>column.id} premium={true} premiumActive={data.IsPremium} busy={pending||!claimable} collecting={claiming?.id===column.id&&claiming?.premium} onclaim={()=>claim(column.premium,true)}/>
                            </div>
                        {/each}
                    </div>
                </div>
                {#if feedback}<p class="regal-bp-feedback" role="status">{feedback}</p>{/if}
            {:else if selected==='tasks'}
                <div class="regal-bp-task-page">
                    <div class="regal-bp-task-heading"><div><small>Сезон {data.Season}</small><h2>Задания</h2></div><div class="regal-bp-periods" role="group" aria-label="Период заданий"><button type="button" class:active={taskPeriod==='day'} onclick={()=>taskPeriod='day'}>Ежедневные</button><button type="button" class:active={taskPeriod==='week'} onclick={()=>taskPeriod='week'}>Еженедельные</button></div></div>
                    <div class="regal-bp-task-grid">
                    {#each selectedTasks as task}<article class="regal-bp-task" class:done={task.Done}>
                        <header><strong>{task.Name||task.Text}</strong><b>+{task.Exp} BP XP</b></header>
                        {#if task.Name&&task.Name!==task.Text}<p class="regal-bp-task-detail">{task.Text}</p>{/if}
                        <div class="regal-bp-task-content"><div class="regal-bp-task-bottom"><span>{task.Done?'Выполнено':`${task.Count} / ${task.MaxCount}`}</span><b>{taskPercent(task)}%</b></div><div class="regal-bp-task-progress" role="progressbar" aria-label="Прогресс задания" aria-valuemin="0" aria-valuemax={Math.max(1,task.MaxCount)} aria-valuenow={Math.min(task.Count,Math.max(1,task.MaxCount))}><i style:width={taskPercent(task)+'%'}></i></div></div>
                    </article>{/each}
                    {#if !selectedTasks.length}<p class="regal-bp-task-empty">Нет заданий</p>{/if}
                    </div>
                </div>
            {:else}
                <div class="regal-bp-task-page"><div class="regal-bp-task-heading"><div><small>Сезон {data.Season}</small><h2>Сеть заданий</h2></div></div>
                    <div class="regal-bp-task-grid">{#each data.Missions as task}
                        <article class="regal-bp-task" class:locked={!task.Available} class:done={task.Claimed}>
                            <header><strong>{task.Name||task.Text}</strong><button type="button" class="regal-bp-help" aria-label={task.Text}>?<span>{task.Text}</span></button></header>
                            <div class="regal-bp-task-content"><div class="regal-bp-task-bottom"><span>{task.Claimed?'Получено':task.Done?'Выполнено':task.Selected?'Активно':task.Available?`${task.Count} / ${task.MaxCount}`:'Закрыто'}</span><b>${new Intl.NumberFormat('ru-RU').format(task.Money)} · +{task.Exp} BP XP</b></div><div class="regal-bp-task-progress" role="progressbar" aria-label="Прогресс задания" aria-valuemin="0" aria-valuemax={Math.max(1,task.MaxCount)} aria-valuenow={Math.min(task.Count,Math.max(1,task.MaxCount))}><i style:width={taskPercent(task)+'%'}></i></div></div>
                        </article>
                    {/each}{#if !data.Missions.length}<p class="regal-bp-task-empty">Нет заданий</p>{/if}</div>
                </div>
            {/if}
        </div>
    {/if}
</section>
