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

<div class="main">
    <div class="main__box">
        <form class="main__forms" on:submit|preventDefault={onLogin}>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => loginInput = value} value={loginInput} isFocus={loginIsFocus} placeholder={translateText('player2', 'Логин или почта')} type="text" icon="auth-user"/>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => passwordInput = value} value={passwordInput} isFocus={passwordIsFocus} placeholder={translateText('player2', 'Пароль')} type="password" icon="auth-lock"/>
            <div class="box-flex">
                <button type="submit" class="native-auth-button main__button main_button_size_large">
                    <span class="main__button_left box-center">{translateText('player2', 'Войти')}</span>
                    <span class="main__button_right box-center">
                        <span class="main__button_square box-center">
                            <span class="auth-arrow"></span>
                        </span>
                    </span>
                </button>
                <div class="main__button main_button_size_small box-center">
                    <div class="main__button_bottom box-center">
                        <div class="main__button_rectangle box-center">{language}</div>
                    </div>
                </div>
            </div>
            <button type="button" class="main__button main_button_size_large main__button_restore native-auth-button" on:click={() => OnSelectViews("Restore")}>
                <span class="main__button_left box-center none">{translateText('player2', 'Восстановление')}</span>
            </button>
        </form>
        <div class="main__scroll"></div>
    </div>
</div>