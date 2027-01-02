<script>
	import Authentication from './authentication/index.svelte';
    import Welcome from './welcome.svelte';
    import '../regal-figma-entry.css';
	import Registration from './registration/index.svelte';
	import News from './../news/index.svelte';
    import Restore from './restore/index.svelte';
    import { onDestroy } from "svelte";
    import { addListernEvent } from 'api/functions'
    import { executeClient } from 'api/rage';
    let registrationCode = '';
    const verifyRegistration = () => {
        if (/^\d{8}$/.test(registrationCode)) executeClient('client.registration.verify', registrationCode);
        registrationCode = '';
    };

    import { isInput, isSend } from '@/views/player/newauthentication/store.js';
    import {accountLogin} from "store/account";

    let PagesSorted = ["News", "Welcome", "Authentication", "Registration", "Restore"];

    const Views = {
        Welcome,
        Authentication,
        Registration,
        News,
        Restore
    }
    let SelectViews = "Welcome";

    const OnSelectViews = (view) => {
        if ($accountLogin === -99 || $isSend || SelectViews === view)
            return;
        
        SelectViews = view;
    }

    function onClickQ() {
        if ($accountLogin === -99 || $isSend) return;
        let index = PagesSorted.findIndex (p => p === SelectViews)
        
        if(--index >= 0) {
            SelectViews = PagesSorted [index];
        }
    }

    function onClickE() {
        if ($accountLogin === -99 || $isSend) return;
        let index = PagesSorted.findIndex (p => p === SelectViews)

        if (++index < PagesSorted.length) {
            SelectViews = PagesSorted [index];
        }
    }
    
    const onKeyUp = (event) => {
        if ($accountLogin === -99 || $isInput || event.target instanceof HTMLInputElement || $isSend || event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select"))
            return;
        const { keyCode } = event;
        
        if(keyCode == 27 && SelectViews !== "Welcome") {OnSelectViews("Welcome");} else if(keyCode == 81) {
            onClickQ ();
        } else if(keyCode == 69) { 
            onClickE ();
        }
    }

    addListernEvent ("isSendEmailMessage", (toggled) => {
        registrationCode = "";
        isSend.set (toggled)
    })

    const unsubscribeLogin = accountLogin.subscribe((value) => {
        if (value == -99) return;
        SelectViews = "Welcome";
        PagesSorted = ["News", "Welcome", "Authentication", "Registration", "Restore"];
    });
    onDestroy(unsubscribeLogin);
</script>
<svelte:window onkeyup={onKeyUp} />
<div id="newauthentication" class="regal-entry regal-figma-entry" class:regal-entry-welcome={SelectViews==="Welcome"} class:regal-entry-auth={SelectViews==="Authentication" || SelectViews==="Restore"} class:regal-entry-register={SelectViews==="Registration"}>
    <header class="regal-figma-header">
        <div class="regal-figma-brand"><span class="regal-auth-wordmark"></span><span class="regal-figma-divider"></span><span>Лос-Сантос</span></div>
        <div class="regal-figma-header-actions">
            <button type="button" class="regal-figma-header-button" disabled={$accountLogin === -99 || $isSend} onclick={()=>OnSelectViews(SelectViews==="News"?"Welcome":"News")}>{SelectViews==="News"?"В меню":"Новости"}</button>
            <span class="regal-figma-header-button" aria-label="Язык интерфейса русский">RU</span>
        </div>
    </header>
    <svelte:component this={Views[SelectViews]} OnSelectViews={OnSelectViews} />
    {#if SelectViews!=="Welcome" && SelectViews!=="News"}
        <footer class="regal-figma-footer"><button type="button" disabled={$isSend} onclick={()=>OnSelectViews("Welcome")}><kbd>Esc</kbd> Назад</button></footer>
    {/if}
    {#if $isSend}
        <div class="newauthentication__popup regal-verification">
            <section class="regal-verification-card" role="dialog" aria-modal="true" aria-label="Подтверждение электронной почты">
                <div class="regal-auth-eyebrow">БЕЗОПАСНОСТЬ АККАУНТА</div>
                <div class="newauthentication__popup_title">Подтвердите почту</div>
                <div class="newauthentication__popup_subtitle">Введите восьмизначный код из письма, чтобы завершить регистрацию.</div>
                <form onsubmit={(event) => { event.preventDefault(); verifyRegistration(); }}>
                    <input aria-label="Код из письма" inputmode="numeric" maxlength="8" bind:value={registrationCode} placeholder="00000000" />
                    <button type="submit" class="regal-auth-primary" disabled={!/^\d{8}$/.test(registrationCode)}>Подтвердить <span>→</span></button>
                    <button type="button" class="regal-auth-quiet" onclick={() => isSend.set(false)}>Изменить почту / запросить новый код</button>
                </form>
            </section>
        </div>
    {/if}

</div>
