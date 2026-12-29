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
<div id="newauthentication" class="regal-characters regal-editor-mode">
    <header class="regal-auth-header">
        <div class="regal-auth-brand"><span class="regal-auth-wordmark"></span><span class="regal-auth-brand-divider"></span><span>ROLE PLAY</span></div>
        <div class="regal-auth-server"><span></span> РЕДАКТОР ВНЕШНОСТИ</div>
    </header>
    <div class="newauthentification__characters">
        {#if ready}
            <Create isSendCreator={true}/>
        {/if}
    </div>
</div>
