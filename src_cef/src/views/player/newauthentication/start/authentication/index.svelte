<script>
    import { accountIsSession, accountLogin } from 'store/account';
    import { executeClient } from 'api/rage';
    import { onMount } from 'svelte';
    import AuthField from '../auth-field.svelte';
    import EnterHint from '../enter-hint.svelte';
    import userIcon from '../../art/user.svg';
    import lockIcon from '../../art/lock.svg';
    import signInIcon from '../../art/sign-in.svg';
    export let OnSelectViews;
    let loginInput='', passwordInput='', loginIsFocus=false,passwordIsFocus=false;
    let rememberLogin=true;
    onMount(()=>accountLogin.subscribe(value=>{
        if(value===-99)return;
        if(value===-1||value==="-1"){loginIsFocus=true;loginInput='';}
        else {passwordIsFocus=true;loginInput=String(value);}
    }));
    const onLogin=()=>{
        if(loginInput&&passwordInput&&!$accountIsSession&&$accountLogin!==-99)executeClient("client:OnSignInv2",loginInput,passwordInput,rememberLogin);
    };
</script>
<main class="regal-figma-stage">
    <section class="regal-figma-auth" aria-label="Авторизация">
        <h2 class="regal-figma-title">АВТОРИЗАЦИЯ</h2>
        <form class="regal-auth-form regal-figma-form regal-figma-glass" onsubmit={e=>{e.preventDefault();onLogin();}}>
            <AuthField bind:value={loginInput} label="Логин или почта" placeholder="Введите логин или почту" icon={userIcon} persistentLabel={true} autofocus={loginIsFocus}/>
            <AuthField bind:value={passwordInput} label="Пароль" placeholder="Введите пароль" icon={lockIcon} password={true} persistentLabel={true} autofocus={passwordIsFocus}/>
            <div class="regal-figma-options"><label><input type="checkbox" bind:checked={rememberLogin}/> Запомнить меня</label><button class="regal-figma-link" type="button" onclick={()=>OnSelectViews("Restore")}>Забыли пароль?</button></div>
            <button type="submit" class="regal-figma-primary" disabled={!loginInput||!passwordInput||$accountIsSession||$accountLogin===-99}><img src={signInIcon} alt=""/><span>Войти</span><EnterHint/></button>
            <div class="regal-figma-switch">Нет аккаунта? <button type="button" class="regal-figma-link" onclick={()=>OnSelectViews("Registration")}>Зарегистрироваться</button></div>
        </form>
    </section>
</main>
