<script>
    import {onMount,onDestroy,tick} from 'svelte';
    import {buttonKeyDown,buttonKeyUp} from 'api/keyboard-access.mjs';
    import {addListernEvent} from 'api/functions';
    import {executeClientAsyncToGroup} from 'api/rage';
    import {orderedRows,groupRows,photoDate} from 'api/phone-gallery.mjs';
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import Photo from './photo.svelte';
    import './gallery.sass';

    let data=[],loading=true,error='',selectedLink=null,confirm=false,deleting=false;
    let generation=0,disposed=false,trashButton,cancelButton;
    $: groups=groupRows(data);
    $: selected=data.find(row=>row[0]===selectedLink)||null;
    $: details=selected?photoDate(selected):null;
    async function refresh(){
        const request=++generation;
        let timer;
        try{
            const raw=await Promise.race([executeClientAsyncToGroup('getGallery'),new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('timeout')),6000)})]);
            const rows=orderedRows(raw);
            if(disposed||request!==generation)return;
            if(rows===null){error='Не удалось загрузить фото';return;}
            data=rows;error='';
            if(selectedLink!==null&&!data.some(row=>row[0]===selectedLink)){selectedLink=null;confirm=false;}
        }catch{if(!disposed&&request===generation)error='Не удалось загрузить фото';}
        finally{clearTimeout(timer);if(!disposed&&request===generation)loading=false;}
    }
    function select(row){if(!deleting){selectedLink=row[0];error='';}}
    async function openConfirm(){if(!selected||deleting)return;confirm=true;error='';await tick();cancelButton?.focus();}
    async function closeConfirm(){if(deleting)return;confirm=false;await tick();trashButton?.focus();}
    function closePhoto(){if(!deleting){selectedLink=null;confirm=false;error='';}}
    async function remove(){
        if(!confirm||!selected||deleting)return;
        const link=selected[0];deleting=true;error='';
        let timer;
        try{
            const accepted=await Promise.race([executeClientAsyncToGroup('deleteGallery',link),new Promise(resolve=>{timer=setTimeout(()=>resolve(false),10000)})]);
            if(disposed)return;
            if(accepted!==true){error='Не удалось удалить фото. Попробуйте ещё раз.';return;}
            // Success was explicitly confirmed by the owning character's server.
            // Its native cache now contains the authoritative updated list.
            selectedLink=null;confirm=false;await refresh();
        }catch{if(!disposed){error='Не удалось удалить фото. Попробуйте ещё раз.';}}
        finally{clearTimeout(timer);if(!disposed)deleting=false;}
    }
    addListernEvent('phoneGalleryUpdated',refresh);
    onMount(refresh);
    onDestroy(()=>{disposed=true;generation++;});
</script>
<section class="newphone__gallery regal-photo-app" aria-label="Фото">
    <div class="regal-photo-surface" inert={confirm}>
        <Header light={true}/>
        {#if !selected}
            <h1>Фото</h1>
            <div class="regal-photo-scroll">
                {#if loading}<p class="regal-photo-state" role="status">Загрузка фото…</p>
                {:else if error&&data.length===0}
                    <p class="regal-photo-state" role="alert">{error}</p>
                    <button class="regal-photo-retry" type="button" onclick={()=>{loading=true;refresh();}} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button>
                {:else if data.length===0}<p class="regal-photo-state">Нет фотографий</p>
                {/if}
                {#each groups as group (group.day)}
                    <h2>{group.title}</h2>
                    <div class="regal-photo-grid">
                        {#each group.rows as row,index}
                            <button type="button" class="regal-photo-tile" aria-label={`Открыть фото ${index+1}, ${group.title} ${photoDate(row).time}`} onclick={()=>select(row)} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><Photo link={row[0]}/></button>
                        {/each}
                    </div>
                {/each}
            </div>
            {#if data.length>0}<div class="regal-photo-count">{data.length} фото</div>{/if}
        {:else}
            <div class="regal-photo-header">
                <button class="regal-photo-round" type="button" aria-label="Назад к фотографиям" onclick={closePhoto} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 4-8 8 8 8"/></svg></button>
                <div class="regal-photo-date"><strong>{details.title}</strong>{#if details.time}<small>{details.time}</small>{/if}</div>
                <span aria-hidden="true"></span>
            </div>
            <div class="regal-photo-view"><Photo link={selected[0]} fit="contain"/></div>
            <div class="regal-photo-strip" aria-label="Другие фотографии">
                {#each data as row,index}
                    <button type="button" class="regal-photo-thumb" class:active={row[0]===selectedLink} aria-label={`Фото ${index+1}`} aria-pressed={row[0]===selectedLink} onclick={()=>select(row)} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><Photo link={row[0]}/></button>
                {/each}
            </div>
            <div class="regal-photo-tools"><button bind:this={trashButton} class="regal-photo-round regal-photo-trash" type="button" aria-label="Удалить фотографию" onclick={openConfirm} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h16M9 6V3h6v3m3 0-1 16H7L6 6M10 10v8m4-8v8"/></svg></button></div>
        {/if}
        <HomeButton/>
    </div>
    {#if confirm&&selected}
        <div class="regal-photo-scrim" role="dialog" aria-modal="true" aria-label="Удаление фотографии">
            {#if error}<p class="regal-photo-error" role="alert">{error}</p>{/if}
            <button type="button" class="regal-photo-delete" disabled={deleting} onclick={remove} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Удалить фото</button>
            <button bind:this={cancelButton} type="button" disabled={deleting} onclick={closeConfirm} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Отмена</button>
        </div>
    {/if}
</section>
