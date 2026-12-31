<script>
    import {onMount,onDestroy,tick} from 'svelte';
    import {get} from 'svelte/store';
    import router from 'router';
    import {fade} from 'svelte/transition';
    import {executeClient,executeClientAsyncToGroup} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {buttonKeyDown,buttonKeyUp} from 'api/keyboard-access.mjs';
    import {orderedRows,groupRows,displayLink,photoDate} from 'api/phone-gallery.mjs';
    import {selectedImage,selectedImageFunc} from '../../stores';
    import Photo from './photo.svelte';
    import './gallery.sass';
    export let selectOnly=false;
    let useImage=selectOnly, data=[],loading=true,error='',opening=false;
    let generation=0,disposed=false,launchTimer=null,phoneClass=null,stagedCallback=null,launched=false;
    $: groups=groupRows(data.filter(row=>displayLink(row[0])));
    async function refresh(){
        const request=++generation;let timer;
        try{
            const raw=await Promise.race([executeClientAsyncToGroup('getGallery'),new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('timeout')),6000)})]);
            const rows=orderedRows(raw);
            if(disposed||request!==generation)return;
            if(rows===null){error='Не удалось загрузить фото';return;}
            data=rows;error='';
        }catch{if(!disposed&&request===generation)error='Не удалось загрузить фото';}
        finally{clearTimeout(timer);if(!disposed&&request===generation)loading=false;}
    }
    function onCancel(){selectedImage.set(false);selectedImageFunc.set(false);}
    function select(row){
        if(opening||disposed||typeof $selectedImageFunc!=='function'||!displayLink(row[0])||!data.some(item=>item[0]===row[0]))return;
        const fn=$selectedImageFunc;onCancel();fn(row[0]);
    }
    function onCamera(){
        if(opening||disposed||typeof $selectedImageFunc!=='function')return;
        const callback=$selectedImageFunc;opening=true;
        phoneClass=document.querySelector('.newphone__image');phoneClass?.classList.add('phone__camera');
        launchTimer=setTimeout(async()=>{
            if(disposed||$selectedImageFunc!==callback)return;
            // Canceling the camera must not overwrite an existing avatar/photo.
            // Real capture preserves the original receiver's pending callback;
            // successful upload is delivered through the guarded cameraLink event.
            stagedCallback=captured=>{if(captured===true)callback(true);};
            window.router.setPopUp('PopupCamera',stagedCallback);
            await tick();
            if(disposed||$selectedImageFunc!==callback)return;
            launched=true;executeClient('camera.open',true,true);
            phoneClass?.classList.remove('phone__camera');onCancel();
        },150);
    }
    addListernEvent('phoneGalleryPickerUpdated',refresh);
    onMount(refresh);
    onDestroy(()=>{
        disposed=true;generation++;clearTimeout(launchTimer);phoneClass?.classList.remove('phone__camera');
        if(stagedCallback&&!launched&&get(router).popupData===stagedCallback&&get(router).popup==='PopupCamera')window.router.setPopUp();
    });
</script>
<div class="newphone__popup regal-gallery-picker" role="dialog" aria-modal="true" aria-label="Выбор фото" in:fade>
    {#if !useImage}
        <button type="button" class="regal-picker-action" onclick={onCamera} disabled={opening} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Сделать фото</button>
        <button type="button" class="regal-picker-action" onclick={()=>useImage=true} disabled={opening} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Выбрать из галереи</button>
        <button type="button" class="regal-picker-action" onclick={onCancel} disabled={opening} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Отмена</button>
    {:else}
        <div class="regal-picker-gridbox">
            <div class="regal-picker-header"><h2>Фото</h2><button type="button" onclick={()=>{if(selectOnly)onCancel();else useImage=false;}} aria-label="Назад" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Отмена</button></div>
            <div class="regal-picker-scroll">
                {#if loading}<p role="status">Загрузка фото…</p>
                {:else if error&&groups.length===0}<p role="alert">{error}</p><button class="regal-picker-action" type="button" onclick={()=>{loading=true;refresh();}} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>Повторить</button>
                {:else if groups.length===0}<p>Нет фотографий</p>{/if}
                {#each groups as group (group.day)}
                    <h3>{group.title}</h3>
                    <div class="regal-picker-grid">
                        {#each group.rows as row,index}
                            <button type="button" aria-label={`Выбрать фото ${index+1}, ${group.title} ${photoDate(row).time}`} onclick={()=>select(row)} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><Photo link={row[0]}/></button>
                        {/each}
                    </div>
                {/each}
            </div>
        </div>
    {/if}
</div>
