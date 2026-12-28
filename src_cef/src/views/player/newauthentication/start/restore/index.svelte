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

<div class="main">
    <div class="main__box">
        <form class="main__forms" on:submit|preventDefault={onSubmitRestore}>
            {#if step === 0}
            <InputCustom setValue={value => login = value} value={login} placeholder="Логин" type="text" icon="auth-user"/>
            {:else}
            <InputCustom setValue={value => code = value} value={code} placeholder="Код из письма (8 цифр)" type="text" icon="auth-user"/>
            <InputCustom setValue={value => password = value} value={password} placeholder="Новый пароль" type="password" icon="auth-user"/>
            <InputCustom setValue={value => repeat = value} value={repeat} placeholder="Повторите пароль" type="password" icon="auth-user"/>
            <button type="button" class="native-auth-button" on:click={() => SetStep(0)}>Запросить новый код</button>
            {/if}
            <div class="box-flex">
                <button type="submit" class="native-auth-button main__button main_button_size_large" style="width:100%;">
                    <span class="main__button_left box-center">Восстановить</span>
                    <span class="main__button_right box-center">
                        <span class="main__button_square box-center">
                            <span class="auth-arrow"></span>
                        </span>
                    </span>
                </button>
            </div>
            <button type="button" class="main__button main_button_size_large native-auth-button" style="width:100%; margin-top: 30px" on:click={() => OnSelectViews("Authentication")}>
                <span class="main__button_left box-center none">Назад</span>
            </button>
        </form>
        <div class="main__scroll"></div>
    </div>
</div>