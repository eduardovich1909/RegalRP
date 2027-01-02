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
    let selected=$state('rewards'),rail=$state(),dragging=$state(false);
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
</script>
<section class="regal-bp" aria-label="Боевой пропуск">
    {#if snapshot.state==='error'}<div class="regal-bp-empty" role="status"><strong>Не удалось загрузить боевой пропуск</strong><button type="button" disabled={pending} onclick={()=>load()}>Повторить</button></div>
    {:else if snapshot.state==='closed'}<div class="regal-bp-empty" role="status">Сезон завершён</div>
    {:else if data && snapshot.scope===$charUUID}
        <div class="regal-bp-hero">
            <div class="regal-bp-season"><span>Сезон {data.Season}</span><strong>Уровень {data.Level}</strong><div class="regal-bp-level-progress"><i style:width={Math.min(100,data.Exp/data.MaxExp*100)+'%'}></i></div><small>{data.Exp} / {data.MaxExp} BP XP</small></div>
            <div class="regal-bp-stat"><small>До бонуса</small><strong>{formatMinutes(Math.max(0,data.BonusMinutes-data.Time))}</strong><span>+{data.BonusExp} BP XP</span></div>
            <div class="regal-bp-stat"><small>Пропуск</small><strong>{data.IsPremium?'Премиум':'Обычный'}</strong><span>{data.Level} / {data.MaxLevel}</span></div>
        </div>
        <nav class="regal-bp-tabs" aria-label="Разделы боевого пропуска">
            <button type="button" class={selected==='rewards'?'active':''} onclick={()=>selected='rewards'}>Награды</button>
            <button type="button" class={selected==='tasks'?'active':''} onclick={()=>selected='tasks'}>Задания</button>
            <button type="button" class={selected==='missions'?'active':''} onclick={()=>selected='missions'}>Сеть заданий</button>
        </nav>
        {#if selected==='rewards'}
            <div class="regal-bp-tracks">
                <div class="regal-bp-track-labels"><div></div><div>Обычные</div><div class="premium">Премиум</div></div>
                <!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions (Scrollable rail requires keyboard and pointer access.) -->
                <div class={"regal-bp-rail"+(dragging?" dragging":"")} bind:this={rail} tabindex="0" role="region" aria-label="Награды по уровням" {@attach wheelAttachment} onkeydown={railKeys} onpointerdown={dragStart} onpointermove={dragMove} onpointerup={dragEnd} onpointercancel={dragEnd} onlostpointercapture={dragEnd}>
                    {#each snapshot.columns as column (column.id)}
                        <div class="regal-bp-column"><div class={"regal-bp-level"+(data.Level>column.id?" reached":"")}>{column.id+1}</div><Reward reward={column.free} reached={data.Level>column.id} busy={pending||!claimable} collecting={claiming?.id===column.id&&!claiming?.premium} onclaim={()=>claim(column.free,false)}/><Reward reward={column.premium} reached={data.Level>column.id} premium={true} premiumActive={data.IsPremium} busy={pending||!claimable} collecting={claiming?.id===column.id&&claiming?.premium} onclaim={()=>claim(column.premium,true)}/></div>
                    {/each}
                </div>
            </div>
            {#if feedback}<p class="regal-bp-feedback" role="status">{feedback}</p>{/if}
        {:else if selected==='tasks'}
            {#each [{title:'Ежедневные',rows:data.Day},{title:'Еженедельные',rows:data.Week}] as section}
                <h3>{section.title}</h3><div class="regal-bp-task-grid">
                {#each section.rows as task}<article class="regal-bp-task"><strong>{task.Text}</strong><div class="regal-bp-task-bottom"><span>{task.Done?'Выполнено':`${task.Count} / ${task.MaxCount}`}</span><b>+{task.Exp} BP XP</b></div></article>{/each}
                {#if !section.rows.length}<p>Нет заданий</p>{/if}</div>
            {/each}
        {:else}
            <div class="regal-bp-task-grid">{#each data.Missions as task}
                <article class={"regal-bp-task"+(!task.Available?" locked":"")}><header><strong>{task.Name||task.Text}</strong><button type="button" class="regal-bp-help" aria-label={task.Text}>?<span>{task.Text}</span></button></header><div class="regal-bp-task-bottom"><span>{task.Claimed?'Получено':task.Done?'Выполнено':task.Selected?'Активно':task.Available?`${task.Count} / ${task.MaxCount}`:'Закрыто'}</span><b>${new Intl.NumberFormat('ru-RU').format(task.Money)} · +{task.Exp} BP XP</b></div></article>
            {/each}{#if !data.Missions.length}<p>Нет заданий</p>{/if}</div>
        {/if}
    {/if}
</section>
