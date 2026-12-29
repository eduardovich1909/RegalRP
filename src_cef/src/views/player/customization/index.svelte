<script>
    import { gender, updateGender, initExistingCreator } from 'store/customization';
    import Create from '@/views/player/newauthentication/chars/create/index.svelte';
    import '@/views/player/newauthentication/fonts/auth/auth.css';
    import '@/views/player/newauthentication/main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import '@/views/player/newauthentication/regal-onboarding.css';
    import { executeClient } from 'api/rage';
    import { onMount } from 'svelte';
    let ready=false;
    onMount(async()=>{await initExistingCreator();ready=true;});
    const MouseUse=toggled=>executeClient("client.camera.toggled",toggled);
</script>
<div id="newauthentication" class="regal-characters">
    <header class="regal-auth-header">
        <div class="regal-auth-brand"><span class="regal-auth-wordmark"></span><span class="regal-auth-brand-divider"></span><span>ROLE PLAY</span></div>
        <div class="regal-auth-server"><span></span> РЕДАКТОР ВНЕШНОСТИ</div>
    </header>
    <div class="newauthentification__characters">
        {#if ready}
            <section class="regal-character-list" onmouseenter={()=>MouseUse(false)} onmouseleave={()=>MouseUse(true)}>
                <div class="regal-auth-eyebrow">ВАША ВНЕШНОСТЬ</div>
                <h2>Настрой персонажа</h2>
                <p>Параметры изменяются в реальном времени.</p>
                <div class="regal-character-card active">
                    <div class="regal-character-card-detail">
                        <div class="regal-field-label">Пол персонажа</div>
                        <div class="regal-gender-row">
                            <button type="button" class:active={$gender} aria-pressed={$gender} onclick={()=>updateGender(0,true)}>Мужчина</button>
                            <button type="button" class:active={!$gender} aria-pressed={!$gender} onclick={()=>updateGender(0,false)}>Женщина</button>
                        </div>
                    </div>
                </div>
            </section>
            <Create isSendCreator={true}/>
        {/if}
    </div>
</div>
