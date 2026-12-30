<script>
    export let OnSelectViews;
    import { executeClient } from 'api/rage';
    import AuthField from '../auth-field.svelte';
    import EnterHint from '../enter-hint.svelte';
    import userIcon from '../../art/user.svg';
    import mailIcon from '../../art/email.svg';
    import lockIcon from '../../art/lock.svg';
    import nextIcon from '../../art/next.svg';
    import { onMount, onDestroy } from 'svelte';
    let step = 0, login = "", code = "", password = "", repeat = "";
    const SetStep = value => {
        if (value === 3) { password = repeat = code = ""; OnSelectViews("Authentication"); return; }
        if (value === 0 || value === 1) { step = value; code = password = repeat = ""; }
    };
    onMount(() => window.events.addEvent("cef.authentication.restoreStep", SetStep));
    onDestroy(() => window.events.removeEvent("cef.authentication.restoreStep", SetStep));
    $: ready=step===0?Boolean(login.trim()):/^\d{8}$/.test(code)&&password.length>=10&&password.length<=128&&password===repeat;
    const onSubmitRestore = () => {
        if (!ready) return;
        if (step === 0) {
            executeClient("restorepass", 0, login.trim(), "");
        } else {
            executeClient("restorepass", 1, code, password);
            code = password = repeat = "";
        }
    };
</script>
<main class="regal-figma-stage">
    <section class="regal-figma-auth regal-figma-restore" aria-label="Восстановление доступа">
        <h2 class="regal-figma-title" aria-label="Восстановление доступа">ВОССТАНОВЛЕНИЕ<br/>ДОСТУПА</h2>
        <form class="regal-auth-form regal-figma-form regal-figma-glass" onsubmit={e=>{e.preventDefault();onSubmitRestore();}}>
            <p class="regal-figma-note">{step===0?'Укажите логин для получения кода на почту.':'Введите 8-значный код из письма и новый пароль.'}</p>
            {#if step===0}
                <AuthField bind:value={login} label="Логин" icon={userIcon} persistentLabel={true}/>
            {:else}
                <AuthField bind:value={code} label="Код из письма" icon={mailIcon} inputMode="numeric" invalid={Boolean(code&&!/^\d{8}$/.test(code))}/>
                <AuthField bind:value={password} label="Новый пароль" icon={lockIcon} password={true} invalid={Boolean(password&&(password.length<10||password.length>128))}/>
                <AuthField bind:value={repeat} label="Повторите пароль" icon={lockIcon} password={true} invalid={Boolean(repeat&&password!==repeat)}/>
                <button type="button" class="regal-figma-link" onclick={()=>SetStep(0)}>Запросить новый код</button>
            {/if}
            <button type="submit" class="regal-figma-primary" disabled={!ready}><img src={nextIcon} alt=""/><span>{step===0?'Получить код':'Изменить пароль'}</span><EnterHint/></button>
            <div class="regal-figma-switch"><button type="button" class="regal-figma-link" onclick={()=>OnSelectViews("Authentication")}>Вернуться ко входу</button></div>
        </form>
    </section>
</main>
