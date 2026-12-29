<script>
    import { translateText } from 'lang'
    import { accountIsSession } from 'store/account'
    import { executeClient } from 'api/rage'
    import InputCustom from 'components/input/index.svelte'
    import { accountLogin } from 'store/account'
    import { onMount } from 'svelte'
    export let OnSelectViews;
    let loginInput;
    let loginIsFocus = false;
    let passwordInput;
    let passwordIsFocus = false;

    onMount (() => {
        return accountLogin.subscribe((value) => {
            if (value == -99) return;
            if (value == -1 || value == "-1") loginIsFocus = true;
            else {
                passwordIsFocus = true;
                loginInput = value;
            }
        });
    });

    const onLogin = () => {
        if (loginInput && passwordInput && !$accountIsSession && loginInput.length && passwordInput.length && $accountLogin !== -99) 
            executeClient ("client:OnSignInv2", loginInput, passwordInput);
    }


    let language = "?";
</script>

<main class="regal-auth-stage">
    <section class="regal-auth-card" aria-label="Авторизация">
        <div class="regal-auth-eyebrow">ЛИЧНЫЙ АККАУНТ</div>
        <h2>С возвращением</h2>
        <p>Войдите в аккаунт, чтобы продолжить игру.</p>
        <form class="regal-auth-form" on:submit|preventDefault={onLogin}>
            <div class="regal-field-label">Логин или почта</div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => loginInput = value} value={loginInput} isFocus={loginIsFocus} placeholder={translateText('player2', 'Введите логин или почту')} type="text" icon="auth-user"/>
            <div class="regal-field-label">Пароль <span class="regal-input-language">{language === '?' ? '—' : language.toUpperCase()}</span></div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => passwordInput = value} value={passwordInput} isFocus={passwordIsFocus} placeholder={translateText('player2', 'Введите пароль')} type="password" icon="auth-lock"/>
            <button type="submit" class="regal-auth-primary" disabled={!loginInput || !passwordInput || $accountIsSession || $accountLogin === -99}>Войти в игру <span>→</span></button>
            <button type="button" class="regal-auth-quiet" on:click={() => OnSelectViews("Restore")}>Забыли пароль?</button>
        </form>
        <div class="regal-auth-help">Ваши данные не отображаются другим игрокам.</div>
    </section>
</main>
