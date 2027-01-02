<script>
    import HouseIcon from './house-icon.svelte';
    import { onDestroy,tick } from 'svelte';
    import { TimeFormat } from 'api/moment';
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup, modal}=propertyBridge();
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    export let snapshot;
    export let onSelectedViewHouse;
    export let selectedId;
    export let reloadHouse;
    let selectedName=null,confirm=false,pending=false,pendingRevision=null,expired=false,timeout,error='',cancelButton,evictButton;
    $: residentsData=snapshot.residentsData;
    $: residentActions=snapshot.residentActions;
    $: selected=selectedName&&residentsData[selectedName]||null;
    $: reconcile(snapshot);
    function reconcile(data){
        if(selectedName&&!Object.hasOwn(data.residentsData,selectedName)){selectedName=null;confirm=false;}
        if(pendingRevision!==null&&data.revision!==pendingRevision){
            pendingRevision=null;pending=false;expired=false;clearTimeout(timeout);confirm=false;
            error=data.residentResult===false?'Не удалось изменить доступ жильца.':'';
        }
    }
    const displayName=name=>name.replace(/_/g,' ');
    const date=resident=>resident?.Date?TimeFormat(resident.Date,'DD.MM.YYYY HH:mm'):'—';
    const can=(name,action,actions)=>!!actions[name]?.includes(action);
    $: needsRetry=expired||snapshot.residentPending===true&&!pending;
    function select(name){selectedName=name;confirm=false;error='';}
    function back(){if(pending)return;if(confirm){cancel();return;}if(selectedName)select(null);else onSelectedViewHouse('Menu');}
    async function openConfirm(){
        if(pending||pendingRevision!==null||!selected||!can(selectedName,'dell',residentActions))return;
        confirm=true;await tick();cancelButton?.focus();
    }
    async function cancel(){if(pending)return;confirm=false;await tick();evictButton?.focus();}
    function submit(action){
        if(pending||pendingRevision!==null||!selected||!can(selectedName,action,residentActions))return;
        if(!window.loaderData.delay('house.resident.action',1))return;
        pending=true;expired=false;pendingRevision=snapshot.revision;error='';
        // Do not change access or remove a resident until the server supplies a matching snapshot.
        if(action==='dell')executeClientToGroup('house.rDell',selectedName);
        else executeClientToGroup('house.rAccess',selectedName,action);
        timeout=setTimeout(()=>{pending=false;expired=true;confirm=false;error='Ответ сервера не получен. Обновите данные дома.';},8000);
    }
    $: modal(confirm);
    function keyup(e){if(confirm&&e.key==='Escape'){e.preventDefault();e.stopPropagation();cancel();}}
    onDestroy(()=>{modal(false);clearTimeout(timeout);});
</script>
<svelte:window onkeyup={keyup}/>
<section class="rh-resident-surface" inert={confirm}>
    <button type="button" class="rh-back" data-keyboard-control onclick={back} disabled={pending} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><span>‹</span>{selected?'Жильцы':`Дом №${selectedId}`}</button>
    {#if needsRetry}<button type="button" class="rp-action rh-retry" data-keyboard-control onclick={reloadHouse} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Обновить данные дома</button>{/if}
    {#if !selected}
        <h2 class="rh-title">Жильцы</h2>
        {#if error}<p class="rh-message" role="alert">{error}</p>{/if}
        {#if Object.keys(residentsData).length}
            <div class="rh-group">
                {#each Object.keys(residentsData) as name (name)}
                    <button type="button" data-keyboard-control class="rh-row rh-resident-row" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>select(name)}>
                        <span class="rh-avatar"><HouseIcon kind="person"/></span>
                        <span class="rh-resident-copy"><strong>{displayName(name)}</strong><small>{date(residentsData[name])}</small></span><span class="rh-chevron" aria-hidden="true">›</span>
                    </button>
                {/each}
            </div>
        {:else}<div class="rp-empty">Жильцов нет</div>{/if}
    {:else}
        <h2 class="rh-title">{displayName(selectedName)}</h2>
        <div class="rh-profile"><span class="rh-avatar rh-avatar-large"><HouseIcon kind="person"/></span><small>Дата подселения</small><strong>{date(selected)}</strong></div>
        <div class="rh-group rh-access">
            {#each [{action:'isFurniture',label:'Доступ к мебели'},{action:'isPark',label:'Доступ к парковке'}] as item}
                <button type="button" role="switch" aria-label={item.label} aria-checked={selected[item.action]===true} class="rh-row" data-keyboard-control disabled={pending||pendingRevision!==null||!can(selectedName,item.action,residentActions)} onclick={()=>submit(item.action)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><span>{item.label}</span><span class="rh-switch" class:enabled={selected[item.action]===true}><i></i></span></button>
            {/each}
        </div>
        <button bind:this={evictButton} type="button" class="rh-evict rh-danger" data-keyboard-control disabled={pending||pendingRevision!==null||!can(selectedName,'dell',residentActions)} onclick={openConfirm} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Выселить</button>
        {#if pending}<p class="rh-message" role="status">Ожидание ответа…</p>{/if}
        {#if error}<p class="rh-message" role="alert">{error}</p>{/if}
    {/if}
</section>
{#if confirm&&selected}
    <div class="rh-resident-scrim" role="dialog" aria-modal="true" aria-label="Подтверждение выселения">
        <div class="rh-confirm-card">
            <strong>Выселить {displayName(selectedName)}?</strong><small>Доступ к дому будет снят.</small>
            <button type="button" class="rh-danger" disabled={pending} data-keyboard-control onclick={()=>submit('dell')} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Выселить</button>
        </div>
        <button bind:this={cancelButton} class="rh-cancel" type="button" disabled={pending} data-keyboard-control onclick={cancel} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Отмена</button>
    </div>
{/if}
