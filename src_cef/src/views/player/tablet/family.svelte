<script>
    import {onMount,onDestroy} from 'svelte';
    import {charUUID,charOrganizationID} from 'store/chars';
    import {executeClient} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {buttonKeyDown,buttonKeyUp} from 'api/keyboard-access.mjs';
    export let session,actor,nextFamilyRequest;
    let status='loading',snapshot=null,request=0,timer,mounted=false,previousMembership;
    let query='',filter='all',focused=false;
    const filters=[['all','Все'],['online','Онлайн'],['offline','Офлайн']];
    $: membership=Number($charOrganizationID)||0;
    $: members=snapshot?.members??[];
    $: online=snapshot?.members?.filter(row=>row.online).length??0;
    $: needle=query.trim().toLocaleLowerCase('ru-RU');
    $: filtered=members.filter(row=>(filter==='all'||row.online===(filter==='online'))&&(!needle||row.name.toLocaleLowerCase('ru-RU').includes(needle)||row.rank.toLocaleLowerCase('ru-RU').includes(needle)));
    function focus(value){if(focused===value)return;focused=value;executeClient('client.tablet.property.inputFocus',session,value);}
    const money=new Intl.NumberFormat('ru-RU');
    function load(){
        if($charUUID!==actor)return;
        focus(false);
        clearTimeout(timer);snapshot=null;status='loading';request=nextFamilyRequest();
        timer=setTimeout(()=>{if(status==='loading')status='error';},8000);
        executeClient('client.tablet.family.load',session,request);
    }
    function receive(s,r,scope,id,payload){
        if(!mounted||s!==session||r!==request||scope!==actor||scope!==$charUUID||id>=0&&id!==membership)return;
        clearTimeout(timer);snapshot=null;
        if(id===-1){status='error';return;}
        if(id===0){status='empty';return;}
        try{
            const data=JSON.parse(payload);
            if(!data||data.id!==id||typeof data.name!=='string'||typeof data.role!=='string'||!Number.isSafeInteger(data.balance)||data.balance<0||typeof data.warehouse!=='boolean'||!Array.isArray(data.members)||data.members.some(row=>!Number.isSafeInteger(row.id)||typeof row.name!=='string'||typeof row.rank!=='string'||typeof row.online!=='boolean'))throw Error('Invalid family');
            snapshot=data;status='ready';
        }catch{status='error';}
    }
    addListernEvent('regal.tablet.family',receive);
    onMount(()=>{mounted=true;previousMembership=membership;load();});
    $: if(mounted&&membership!==previousMembership){previousMembership=membership;query='';filter='all';load();}
    onDestroy(()=>{focus(false);mounted=false;clearTimeout(timer);});
</script>
<h1>Моя семья</h1>
{#if status==='loading'}<p class="rt-empty" role="status">Загрузка семьи…</p>
{:else if status==='error'}<div class="rt-empty" role="status">Не удалось загрузить семью<button type="button" class="rt-secondary" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={load}>Повторить</button></div>
{:else if status==='empty'}<div class="rt-empty" role="status">Вы не состоите в семье.</div>
{:else if snapshot}
    <div class="rt-family-heading"><div><h2>{snapshot.name}</h2><p>{snapshot.role}</p></div><button type="button" class="rt-secondary" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>executeClient('client.tablet.family.manage',session,snapshot.id)}>Управление семьёй ›</button><button type="button" class="rt-secondary" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={load}>Обновить</button></div>
    <div class="rt-family-metrics">
        <section><small>Участники</small><strong>{snapshot.members.length}</strong></section>
        <section><small>Онлайн</small><strong>{online}</strong></section>
        <section><small>Баланс семьи</small><strong>${money.format(snapshot.balance)}</strong></section>
        <section><small>Склад</small><strong>{snapshot.warehouse?'Куплен':'Не куплен'}</strong></section>
    </div>
    <div class="rt-family-roster"><div class="rt-roster-title"><h2>Состав</h2><span>{filtered.length} / {members.length}</span></div>
        <div class="rt-roster-controls"><input type="text" maxlength="60" aria-label="Поиск участника" placeholder="Поиск участника" bind:value={query} onfocus={()=>focus(true)} onblur={()=>focus(false)}/><div class="rt-roster-filters" aria-label="Фильтр участников">{#each filters as option}<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-pressed={filter===option[0]} class:active={filter===option[0]} onclick={()=>{focus(false);filter=option[0];}}>{option[1]}</button>{/each}</div></div>
        <div class="rt-family-list">{#each filtered as member (member.id)}<div class="rt-family-member"><span class:online={member.online} class="rt-family-indicator" aria-label={member.online?'Онлайн':'Офлайн'}></span><strong>{member.name}</strong><span>{member.rank}</span></div>{:else}<p class="rt-roster-empty" role="status">Участники не найдены.</p>{/each}</div></div>
{/if}
