<script>
    import {accountLogin} from 'store/account';
    import {executeClient} from 'api/rage';
    import {registrationIssues} from 'api/regal-registration.mjs';
    import AuthField from '../auth-field.svelte';
    import EnterHint from '../enter-hint.svelte';
    import userIcon from '../../art/user.svg';
    import emailIcon from '../../art/email.svg';
    import lockIcon from '../../art/lock.svg';
    import promoIcon from '../../art/promo.svg';
    import registerIcon from '../../art/register-user.svg';
    export let OnSelectViews;
    let regusername='',regemail='',regpass1='',regpass2='',regpromo='';
    $: issues=registrationIssues(regusername,regemail,regpass1,regpass2);
    $: valid=!Object.values(issues).some(Boolean)&&$accountLogin!==-99;
    $: feedback=regusername&&issues.login?'Логин: 3–32 латинские буквы, цифры или _':regemail&&issues.email?'Проверьте адрес электронной почты':regpass1&&issues.password?'Пароль: от 10 до 128 символов':regpass2&&issues.repeat?'Пароли не совпадают':'';
    const onRegister=()=>{if(valid)executeClient("client:OnSignUpv2",regusername,regemail,regpromo,regpass1,regpass2);};
</script>
<main class="regal-figma-stage">
    <section class="regal-figma-auth regal-figma-register" aria-label="Регистрация">
        <h2 class="regal-figma-title">РЕГИСТРАЦИЯ</h2>
        <form class="regal-auth-form regal-figma-form regal-figma-glass" onsubmit={e=>{e.preventDefault();onRegister();}}>
            <AuthField bind:value={regusername} label="Логин" icon={userIcon} invalid={Boolean(regusername&&issues.login)}/>
            <AuthField bind:value={regemail} label="Электронная почта" icon={emailIcon} invalid={Boolean(regemail&&issues.email)} inputMode="email"/>
            <AuthField bind:value={regpass1} label="Пароль" icon={lockIcon} password={true} invalid={Boolean(regpass1&&issues.password)}/>
            <AuthField bind:value={regpass2} label="Повторите пароль" icon={lockIcon} password={true} invalid={Boolean(regpass2&&issues.repeat)}/>
            <AuthField bind:value={regpromo} label="Промокод" icon={promoIcon} optional={true}/>
            <div class="regal-figma-help" aria-live="polite">{#if feedback}<p class="regal-figma-invalid">{feedback}</p>{:else}<p class="regal-figma-note">Пароль: 10–128 символов</p>{/if}</div>
            <button type="submit" class="regal-figma-primary" disabled={!valid}><img src={registerIcon} alt=""/><span>Создать аккаунт</span><EnterHint/></button>
            <div class="regal-figma-switch">Уже есть аккаунт? <button type="button" class="regal-figma-link" onclick={()=>OnSelectViews("Authentication")}>Войти</button></div>
        </form>
    </section>
</main>
