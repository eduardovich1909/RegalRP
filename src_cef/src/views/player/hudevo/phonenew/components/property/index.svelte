<script>
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup, executeClientAsyncToGroup, executeClient}=propertyBridge();
    import { addListernEvent } from 'api/functions';
    import { charUUID } from 'store/chars';
    import { onMount, onDestroy } from 'svelte';
    import PropertyList from './list.svelte';
    import Houses from './houses/index.svelte';
    import Business from './business/index.svelte';
    import './property.sass';
    let catalog={state:'loading',scope:null,rows:[]}, selectedView='PropertyList',selectedId=null;
    let generation=0, destroyed=false, timeout;
    function failure(){catalog={state:'error',scope:null,rows:[]};selectedView='PropertyList';selectedId=null;}
    function load(force=false){
        catalog={state:'loading',scope:null,rows:[]};selectedView='PropertyList';selectedId=null;generation++;
        clearTimeout(timeout);timeout=setTimeout(()=>{if(!destroyed&&catalog.state==='loading')failure();},10000);
        executeClientToGroup('loadProperty',force===true);
    }
    async function read(){
        const seq=++generation;
        try{
            const result=JSON.parse(await executeClientAsyncToGroup('propertyCatalog'));
            if(destroyed||seq!==generation)return;
            if(!result||!Array.isArray(result.rows)||!['ready','loading','error'].includes(result.state))throw Error('Invalid catalogue');
            if(result.state==='ready'&&(!Number.isSafeInteger(result.scope)||result.scope<=0||result.scope!==$charUUID))throw Error('Wrong actor');
            catalog={...result,rows:result.state==='ready'?result.rows.filter(row=>[0,1].includes(row?.type)&&typeof row.isOwner==='boolean'&&(row.type!==1||row.isOwner)&&Number.isSafeInteger(row.id)&&row.id>=0):[]};
            if(catalog.state!=='loading')clearTimeout(timeout);
            if(selectedView!=='PropertyList'&&!catalog.rows.some(row=>row.id===selectedId&&row.type===(selectedView==='Houses'?0:1))){selectedView='PropertyList';selectedId=null;}
        }catch{if(!destroyed&&seq===generation){clearTimeout(timeout);failure();}}
    }
    function select(row){if(catalog.state!=='ready'||catalog.scope!==$charUUID||!catalog.rows.some(x=>x.type===row.type&&x.id===row.id))return;selectedId=row.id;selectedView=row.type===0?'Houses':'Business';}
    function onSelectedView(){load(true);}
    $: if(catalog.state==='ready'&&catalog.scope!==$charUUID)failure();
    addListernEvent('phoneMainPropertyLoad',read);
    onMount(()=>load());
    onDestroy(()=>{destroyed=true;generation++;clearTimeout(timeout);executeClient('client.phone.cancelProperty',selectedView!=='PropertyList');});
</script>
<div class="newphone__rent regal-property" id="regal-property">
    <Header light={true}/>
    <div class="regal-property-content">
        {#if selectedView==='PropertyList'}
            <h2>Имущество</h2>
            {#if catalog.state==='error'}<div class="rp-empty" role="status"><strong>Не удалось загрузить имущество</strong><button type="button" data-keyboard-control class="rp-action" onclick={()=>load(true)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button></div>
            {:else if catalog.state==='ready'}<PropertyList propertyList={catalog.rows} onSelect={select}/>{/if}
        {:else}
            {#if selectedView==='Business'}<header class="rp-detail-title"><button type="button" data-keyboard-control aria-label="Назад к имуществу" onclick={onSelectedView} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>‹</button><strong>Бизнес № {selectedId}</strong></header>{/if}
            {#key selectedId}
                {#if selectedView==='Houses'}<Houses {selectedId} {onSelectedView}/>{:else}<Business {selectedId} {onSelectedView}/>{/if}
            {/key}
        {/if}
    </div>
    <HomeButton/>
</div>
