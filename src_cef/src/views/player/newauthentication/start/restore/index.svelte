<script>
    export let OnSelectViews;
    import { executeClient } from 'api/rage';
    import InputCustom from 'components/input/index.svelte';
    import { onMount, onDestroy } from 'svelte';
    let step = 0, login = "", code = "", password = "", repeat = "";
    const SetStep = value => {
        if (value === 3) { password = repeat = code = ""; OnSelectViews("Authentication"); return; }
        if (value === 0 || value === 1) { step = value; code = password = repeat = ""; }
    };
    onMount(() => window.events.addEvent("cef.authentication.restoreStep", SetStep));
    onDestroy(() => window.events.removeEvent("cef.authentication.restoreStep", SetStep));
    const onSubmitRestore = () => {
        if (step === 0) {
            if (login.trim()) executeClient("restorepass", 0, login.trim(), "");
        } else if (/^\d{8}$/.test(code) && password.length >= 10 && password.length <= 128 && password === repeat) {
            executeClient("restorepass", 1, code, password);
            code = password = repeat = "";
        } else window.notificationAdd(4,9,"Проверьте код и новый пароль (10–128 символов).",3000);
    };
</script>

<main class="regal-auth-stage">
    <section class="regal-auth-card" aria-label="Восстановление доступа">
        <div class="regal-auth-eyebrow">БЕЗОПАСНОСТЬ АККАУНТА</div>
        <h2>Восстановление доступа</h2>
        <p>{step === 0 ? 'Укажите логин для получения кода на почту.' : 'Введите код из письма и новый пароль.'}</p>
        <form class="regal-auth-form" on:submit|preventDefault={onSubmitRestore}>
            {#if step === 0}
                <div class="regal-field-label">Логин</div><InputCustom setValue={value => login = value} value={login} placeholder="Логин" type="text" icon="auth-user"/>
            {:else}
                <div class="regal-field-label">Код из письма</div><InputCustom setValue={value => code = value} value={code} placeholder="8 цифр" type="text" icon="auth-mail"/>
                <div class="regal-field-label">Новый пароль</div><InputCustom setValue={value => password = value} value={password} placeholder="Новый пароль" type="password" icon="auth-lock"/>
                <div class="regal-field-label">Повторите пароль</div><InputCustom setValue={value => repeat = value} value={repeat} placeholder="Повторите пароль" type="password" icon="auth-pass-repeat"/>
                <button type="button" class="regal-auth-quiet" on:click={() => SetStep(0)}>Запросить новый код</button>
            {/if}
            <button type="submit" class="regal-auth-primary">{step === 0 ? 'Получить код' : 'Изменить пароль'} <span>→</span></button>
            <button type="button" class="regal-auth-quiet" on:click={() => OnSelectViews("Authentication")}>← Вернуться ко входу</button>
        </form>
    </section>
</main>
