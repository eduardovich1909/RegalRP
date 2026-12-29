<script>
    import { executeClient } from 'api/rage';
    import { selectIndex } from './../store.js';
    const onBuy=()=>executeClient('buyNewSlot',$selectIndex);
    let enterPressed=false;
    const onKeyDown=event=>{
        if(!event.repeat && event.key==="Enter" && !(event.target instanceof HTMLElement && event.target.closest("button,[role=button],input"))) enterPressed=true;
    };
    const onKeyUp=event=>{
        if(event.key!=="Enter")return;
        const armed=enterPressed;enterPressed=false;
        if(armed && !(event.target instanceof HTMLElement && event.target.closest("button,[role=button],input"))) onBuy();
    };
</script>
<svelte:window onkeydown={onKeyDown} onkeyup={onKeyUp} onblur={()=>enterPressed=false}/>
<section class="regal-character-details" aria-label="Разблокировка слота" onmouseenter={()=>executeClient("client.camera.toggled",false)} onmouseleave={()=>executeClient("client.camera.toggled",true)}>
    <div class="regal-auth-eyebrow">ДОПОЛНИТЕЛЬНЫЙ ПЕРСОНАЖ</div>
    <h2>Новая история</h2>
    <p class="regal-character-caption">Разблокируйте дополнительный слот персонажа.</p>
    <button type="button" class="regal-auth-primary" onclick={onBuy}>Разблокировать слот <span>→</span></button>
</section>
