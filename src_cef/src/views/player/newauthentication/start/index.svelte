<script>
	import Authentication from './authentication/index.svelte';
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

    let PagesSorted = ["News", "Authentication", "Registration", "Restore"];

    const Views = {
        Authentication,
        Registration,
        News,
        Restore
    }
    let SelectViews = "Authentication";

    const OnSelectViews = (view) => {
        if ($isSend || SelectViews === view)
            return;
        
        SelectViews = view;
    }

    function onClickQ() {
        if ($isSend) return;
        let index = PagesSorted.findIndex (p => p === SelectViews)
        
        if(--index >= 0) {
            SelectViews = PagesSorted [index];
        }
    }

    function onClickE() {
        if ($isSend) return;
        let index = PagesSorted.findIndex (p => p === SelectViews)

        if (++index < PagesSorted.length) {
            SelectViews = PagesSorted [index];
        }
    }
    
    const onKeyUp = (event) => {
        if ($isInput || event.target instanceof HTMLInputElement || $isSend)
            return;
        const { keyCode } = event;
        
        if(keyCode == 81) {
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
        if (value == -1 || value == "-1") {
            SelectViews = "Registration";
            PagesSorted = ["News", "Registration"];
        }
        else {
            SelectViews = "Authentication";
            PagesSorted = ["News", "Authentication", "Restore"];
        }
    });
    onDestroy(unsubscribeLogin);
</script>
<svelte:window onkeyup={onKeyUp} />
<div id="newauthentication" class="regal-entry">
    <header class="regal-auth-header">
        <div class="regal-auth-brand"><span class="regal-auth-wordmark"></span><span class="regal-auth-brand-divider"></span><span>ROLE PLAY</span></div>
        <nav class="regal-auth-nav" aria-label="Меню входа">
            <button type="button" class="regal-key" onclick={onClickQ} disabled={$isSend} aria-label="Предыдущий раздел">Q</button>
            {#each PagesSorted as page}
                <button type="button" class:active={SelectViews === page} aria-pressed={SelectViews === page} disabled={$isSend} onclick={() => OnSelectViews(page)}>{({News:'Новости', Authentication:'Вход', Registration:'Регистрация', Restore:'Восстановление'})[page]}</button>
            {/each}
            <button type="button" class="regal-key" onclick={onClickE} disabled={$isSend} aria-label="Следующий раздел">E</button>
        </nav>
        <div class="regal-auth-server"><span></span> REGAL ROLE PLAY</div>
    </header>
    {#if SelectViews !== 'News'}
        <aside class="regal-auth-welcome">
            <div class="regal-auth-eyebrow">LOS SANTOS · SAN ANDREAS</div>
            <h1>Твоя история<br />начинается здесь.</h1>
            <p>Открытый мир. Свой путь.<br />Создай жизнь своего персонажа.</p>
        </aside>
    {/if}
    <svelte:component this={Views[SelectViews]} OnSelectViews={OnSelectViews} />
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
    <footer class="regal-auth-footer">REGAL RP <span>·</span> Играй свою историю</footer>
</div>
