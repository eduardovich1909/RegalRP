<script>
    import { translateText } from 'lang'
    import InputCustom from 'components/input/index.svelte'
    import { accountLogin } from 'store/account'
    
    import { executeClient } from 'api/rage'

    let regusername = "",
        regemail = "",
        regpass1 = "",
        regpass2 = "",
        regpromo = "";

    const onRegister = () => {
        if(
            regusername &&
            regemail &&
            regpass1 &&
            regpass2 && regpass1 === regpass2 && $accountLogin !== -99) {

            executeClient ('client:OnSignUpv2', regusername, regemail, regpromo, regpass1, regpass2);
        }
    }
    let language = "?";
</script>

<main class="regal-auth-stage regal-auth-stage-registration">
    <section class="regal-auth-card" aria-label="Регистрация">
        <div class="regal-auth-eyebrow">НОВЫЙ АККАУНТ</div>
        <h2>Создай аккаунт</h2>
        <p>Первый шаг к собственной истории в Los Santos.</p>
        <form class="regal-auth-form" on:submit|preventDefault={onRegister}>
            <div class="regal-field-label">Логин</div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => regusername = value} value={regusername} placeholder="Придумайте логин" type="text" icon="auth-user"/>
            <div class="regal-field-label">Электронная почта</div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => regemail = value} value={regemail} placeholder="name@example.com" type="email" icon="auth-mail"/>
            <div class="regal-field-label">Пароль <span class="regal-input-language">{language === '?' ? '—' : language.toUpperCase()}</span></div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => regpass1 = value} value={regpass1} placeholder="Придумайте пароль" type="password" icon="auth-lock"/>
            <div class="regal-field-label">Повторите пароль</div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => regpass2 = value} value={regpass2} placeholder="Повторите пароль" type="password" icon="auth-pass-repeat"/>
            {#if regpass1 && regpass2 && regpass1 !== regpass2}<small class="regal-auth-error">Пароли не совпадают</small>{/if}
            <div class="regal-field-label">Промокод <span class="regal-optional">необязательно</span></div>
            <InputCustom updateLang={(lang) => language = lang} setValue={(value) => regpromo = value} value={regpromo} placeholder="Введите промокод" type="text" icon="auth-gift"/>
            <button type="submit" class="regal-auth-primary" disabled={!regusername || !regemail || !regpass1 || !regpass2 || regpass1 !== regpass2 || $accountLogin === -99}>Создать аккаунт <span>→</span></button>
        </form>
    </section>
</main>
