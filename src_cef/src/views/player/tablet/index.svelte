<script>
    import {onMount,onDestroy,setContext} from 'svelte';
    import {charUUID,charOrganizationID} from 'store/chars';
    import router from 'router';
    import {executeClient} from 'api/rage';
    import {propertyBridge} from 'api/property-rage';
    import {addListernEvent} from 'api/functions';
    import {buttonKeyDown,buttonKeyUp} from 'api/keyboard-access.mjs';
    import Houses from '@/views/player/hudevo/phonenew/components/property/houses/index.svelte';
    import Business from '@/views/player/hudevo/phonenew/components/property/business/index.svelte';
    import FamilyOverview from './family.svelte';
    import PropertyIcon from '@/views/player/hudevo/phonenew/components/property/icon.svelte';
    import '@/views/player/hudevo/phonenew/components/property/property.sass';
    import './tablet.sass';
    export let session,actor;
    setContext('regal-property-session',session);
    const {executeClientToGroup,executeClientAsyncToGroup}=propertyBridge();
    let page='home',selected=null,status='loading',rows=[],generation=0,destroyed=false,timeout,familyRequest=0;
    const nextFamilyRequest=()=>++familyRequest;
    const tabs=[{id:'family',label:'Моя семья',kind:'people'},{id:'house',label:'Мой дом',kind:'house',type:0},{id:'business',label:'Мой бизнес',kind:'business',type:1}];
    $: homeCount=rows.filter(row=>row.type===0).length;
    $: businessCount=rows.filter(row=>row.type===1).length;
    $: tab=tabs.find(item=>item.id===page);
    $: visible=tab?rows.filter(row=>row.type===tab.type):[];
    function close(release=true){executeClient('client.tablet.close',session,release);}
    function load(force=false){
        generation++;status='loading';rows=[];selected=null;clearTimeout(timeout);
        timeout=setTimeout(()=>{if(!destroyed&&status==='loading')status='error';},10000);
        executeClientToGroup('loadProperty',force);
    }
    async function read(){
        const version=++generation;
        try{
            const value=JSON.parse(await executeClientAsyncToGroup('propertyCatalog'));
            if(destroyed||version!==generation||$charUUID!==actor)return;
            if(!value||!Array.isArray(value.rows)||!['ready','loading','error'].includes(value.state))throw Error('Invalid property');
            if(value.state==='ready'&&value.scope!==actor)throw Error('Wrong actor');
            status=value.state;
            rows=status==='ready'?value.rows.filter(row=>[0,1].includes(row.type)&&Number.isSafeInteger(row.id)&&row.id>=0&&typeof row.isOwner==='boolean'&&(row.type===0||row.isOwner)):[];
            if(status!=='loading')clearTimeout(timeout);
            if(selected&&!rows.some(row=>row.id===selected.id&&row.type===selected.type&&row.isOwner===selected.isOwner))selected=null;
        }catch{if(!destroyed&&version===generation){clearTimeout(timeout);status='error';rows=[];selected=null;}}
    }
    function openPage(id){if(id==='home'||tabs.some(t=>t.id===id)){if(selected)load(true);selected=null;page=id;}}
    function select(row){if(status==='ready'&&$charUUID===actor&&visible.some(item=>item.id===row.id&&item.type===row.type))selected=row;}
    function back(){selected=null;load(true);}
    function keydown(event){if(event.key==='Escape'&&!event.defaultPrevented&&!$router.popup&&!document.querySelector('.regal-tablet [aria-modal=true]')){event.preventDefault();close();}}
    $: if($charUUID!==actor)close(false);
    addListernEvent('phoneMainPropertyLoad',read);
    onMount(()=>load());
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);close(false);});
</script>
<svelte:window onkeydown={keydown}/>
<section class="regal-tablet" aria-label="Планшет REGAL">
    <header class="rt-header"><div class="rt-brand"><small>REGAL</small><strong>Планшет</strong></div><button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class="rt-close" onclick={()=>close()} aria-label="Закрыть планшет">×</button></header>
    <div class="rt-shell" class:rt-home-shell={page==='home'}>
        {#if page!=='home'}<nav class="rt-nav" aria-label="Приложения планшета">
            <button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class:active={page==='home'} onclick={()=>openPage('home')}>Главная</button>
            {#each tabs as item}<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class:active={page===item.id} onclick={()=>openPage(item.id)}><PropertyIcon kind={item.kind}/>{item.label}</button>{/each}
        </nav>{/if}
        <main class="rt-main">
            {#if page==='home'}
                <div class="rt-home-summary">
                    <section class="rt-widget rt-widget-property" aria-label="Имущество">
                        <h2>Имущество</h2>
                        {#if status==='ready'}<div class="rt-widget-values"><button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-label="Открыть список домов" onclick={()=>openPage('house')}><strong>{homeCount}</strong><small>Дома</small></button><button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-label="Открыть список бизнесов" onclick={()=>openPage('business')}><strong>{businessCount}</strong><small>Бизнесы</small></button></div>
                        {:else if status==='loading'}<p role="status">Загрузка имущества…</p>
                        {:else}<p role="status">Имущество недоступно</p><button class="rt-secondary" type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>load(true)}>Повторить</button>{/if}
                    </section>
                    <section class="rt-widget rt-widget-family" aria-label="Семья"><h2>Семья</h2><button type="button" class="rt-widget-link" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-label="Открыть обзор семьи" onclick={()=>openPage('family')}><strong>{Number($charOrganizationID)>0?'Вы состоите в семье':'Вы не состоите в семье'}</strong><span aria-hidden="true">›</span></button></section>
                </div>
                <div class="rt-apps">{#each tabs as item}<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class="rt-app" aria-label={item.label} onclick={()=>openPage(item.id)}><span class="rt-app-icon" data-app={item.id}><PropertyIcon kind={item.kind}/></span><strong>{item.label}</strong></button>{/each}</div>
            {:else if page==='family'}
                <FamilyOverview {session} {actor} {nextFamilyRequest}/>
            {:else}
                <p class="rt-eyebrow">Имущество</p><h1>{tab.label}</h1>
                {#if !selected}
                    {#if status==='loading'}<p role="status" class="rt-empty">Загрузка имущества…</p>
                    {:else if status==='error'}<div class="rt-empty" role="status">Не удалось загрузить имущество<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class="rt-secondary" onclick={()=>load(true)}>Повторить</button></div>
                    {:else}
                        <div class="rt-items">{#each visible as item (`${item.type}:${item.id}`)}<button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class="rt-item" onclick={()=>select(item)}><PropertyIcon kind={tab.kind}/><span><strong>{item.type===0?'Дом':'Бизнес'} № {item.id}</strong><small>{item.isOwner?'Личный':'Подселённый'}</small></span><span>›</span></button>{:else}<p class="rt-empty" role="status">{tab.type===0?'У вас нет доступного дома.':'У вас нет бизнеса.'}</p>{/each}</div>
                    {/if}
                {:else}
                    <div class="rt-property" id="regal-property"><div class="regal-property-content">
                        {#key `${selected.type}:${selected.id}`}
                            {#if selected.type===0}<Houses selectedId={selected.id} onSelectedView={back}/>{:else}<header class="rp-detail-title"><button type="button" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={back} aria-label="Назад к имуществу">‹</button><strong>Бизнес № {selected.id}</strong></header><Business selectedId={selected.id} onSelectedView={back}/>{/if}
                        {/key}
                    </div></div>
                {/if}
            {/if}
        </main>
    </div>
    <footer class="rt-footer"><span></span><span>ESC — закрыть</span></footer>
</section>
