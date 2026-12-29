<script>
    import {accountLogin} from 'store/account';
    import {executeClient} from 'api/rage';
    import AuthField from '../auth-field.svelte';
    import EnterHint from '../enter-hint.svelte';
    import userIcon from '../../art/user.svg';
    import emailIcon from '../../art/email.svg';
    import lockIcon from '../../art/lock.svg';
    import promoIcon from '../../art/promo.svg';
    import registerIcon from '../../art/register-user.svg';
    export let OnSelectViews;
    let regusername='',regemail='',regpass1='',regpass2='',regpromo='';
    $: valid=Boolean(regusername&&regemail&&regpass1&&regpass2&&regpass1===regpass2&&$accountLogin!==-99);
    const onRegister=()=>{if(valid)executeClient("client:OnSignUpv2",regusername,regemail,regpromo,regpass1,regpass2);};
</script>
<main class="regal-figma-stage">
    <section class="regal-figma-auth regal-figma-register" aria-label="Регистрация">
        <h2 class="regal-figma-title">РЕГИСТРАЦИЯ</h2>
        <form class="regal-auth-form regal-figma-form" onsubmit={e=>{e.preventDefault();onRegister();}}>
            <AuthField bind:value={regusername} label="Логин" icon={userIcon}/>
            <AuthField bind:value={regemail} label="Электронная почта" icon={emailIcon}/>
            <AuthField bind:value={regpass1} label="Пароль" icon={lockIcon} password={true}/>
            <AuthField bind:value={regpass2} label="Повторите пароль" icon={lockIcon} password={true}/>
            {#if regpass1&&regpass2&&regpass1!==regpass2}<small class="regal-figma-invalid">Пароли не совпадают</small>{/if}
            <AuthField bind:value={regpromo} label="Промокод" icon={promoIcon} optional={true}/>
            <div class="regal-figma-note">Пароль должен содержать не менее 10 символов</div>
            <button type="submit" class="regal-figma-primary" disabled={!valid}><img src={registerIcon} alt=""/><span>Создать аккаунт</span><EnterHint/></button>
            <div class="regal-figma-switch">Уже есть аккаунт? <button type="button" class="regal-figma-link" onclick={()=>OnSelectViews("Authentication")}>Войти</button></div>
        </form>
    </section>
</main>
