<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
	import Authentication from './authentication/index.svelte';
	import Registration from './registration/index.svelte';
	import News from './../news/index.svelte';
    import Restore from './restore/index.svelte';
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

    accountLogin.subscribe((value) => {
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
</script>
<svelte:window onkeyup={onKeyUp} />
<div id="newauthentication">
    {#if $isSend}
    <div class="newauthentication__popup">
        <div class="newauthentication__popup_title">{translateText('player2', 'Мы отправили письмо вам на почту!')}</div>
        <div class="newauthentication__popup_subtitle">{translateText('player2', 'Подтвердите адрес электронной почты, чтобы перейти к созданию персонажа.')}</div>
        <form onsubmit={(event) => { event.preventDefault(); verifyRegistration(); }}>
            <input aria-label="Код из письма" inputmode="numeric" maxlength="8" bind:value={registrationCode} placeholder="8 цифр" />
            <button type="submit" class="main__button main__button_mail">Подтвердить</button>
            <button type="button" class="main__button main__button_mail" onclick={() => isSend.set(false)}>Изменить почту / запросить новый код</button>
        </form>
        <div class="auth-mail newauthentication__popup_iconmail"></div>
    </div>
    {/if}

    <div class="header">
        <div class="header__logo"></div>
        <div class="box-flex">
            <div class="header-key box-center" class:active={false} onclick={onClickQ} role="button" tabindex={$isSend ? -1 : 0} aria-disabled={$isSend} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-label="Предыдущая вкладка (Q)">
                Q
            </div>
            <div class="header__element" class:active={SelectViews === "News"} onclick={() => OnSelectViews("News")} role="button" tabindex={$isSend ? -1 : 0} aria-disabled={$isSend} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-pressed={SelectViews === "News"}>
                {translateText('player2', 'Новости')}
            </div>
            {#if PagesSorted.includes("Authentication")}
            <div class="header__element" class:active={SelectViews === "Authentication"} onclick={() => OnSelectViews("Authentication")} role="button" tabindex={$isSend ? -1 : 0} aria-disabled={$isSend} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-pressed={SelectViews === "Authentication"}>
                {translateText('player2', 'Авторизация')}
            </div>
            {:else if PagesSorted.includes("Registration")}
            <div class="header__element" class:active={SelectViews === "Registration"} onclick={() => OnSelectViews("Registration")} role="button" tabindex={$isSend ? -1 : 0} aria-disabled={$isSend} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-pressed={SelectViews === "Registration"}>
                {translateText('player2', 'Регистрация')}
            </div>
            {/if}
            <div class="header-key box-center" class:active={false} onclick={onClickE} role="button" tabindex={$isSend ? -1 : 0} aria-disabled={$isSend} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} aria-label="Следующая вкладка (E)">
                E
            </div>
        </div>
        <div class="header__money"></div>
    </div>
    <svelte:component this={Views[SelectViews]} OnSelectViews={OnSelectViews}/>
</div>