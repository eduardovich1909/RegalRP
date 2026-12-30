<script>
    import {onDestroy} from 'svelte';
    import {isInput} from '../store.js';
    import clearIcon from '../art/clear.svg';
    import eyeIcon from '../art/eye.svg';
    export let value='';
    export let label;
    export let placeholder;
    export let icon;
    export let password=false;
    export let persistentLabel=false;
    export let optional=false;
    export let autofocus=false;
    export let invalid=false;
    export let inputMode="text";
    let input,focused=false,revealed=false;
    $: if(autofocus&&input)input.focus();
    const focus=()=>{focused=true;isInput.set(true);};
    const blur=()=>{focused=false;isInput.set(false);};
    onDestroy(()=>{if(focused)isInput.set(false);});
    const clear=()=>{value='';input?.focus();};
</script>
<div class="regal-figma-field" class:focused class:invalid class:regal-figma-field-filled={persistentLabel||Boolean(value)}>
    <img class="regal-figma-field-icon" src={icon} alt=""/>
    <div class="regal-figma-field-content">
        {#if persistentLabel||value}<span>{label}</span>{/if}
        <input bind:this={input} bind:value type={password&&!revealed?'password':'text'}
            placeholder={persistentLabel?'':label} aria-label={placeholder||label} aria-invalid={invalid} inputmode={inputMode} autocomplete="off" spellcheck="false"
            onfocus={focus} onblur={blur}/>
    </div>
    {#if password}<button type="button" class="regal-figma-field-action" aria-label={revealed?'Скрыть пароль':'Показать пароль'} aria-pressed={revealed} onclick={()=>revealed=!revealed}><img src={eyeIcon} alt=""/></button>
    {:else if optional}<small>Необязательно</small>
    {:else if value}<button type="button" class="regal-figma-field-action" aria-label={'Очистить '+label} onclick={clear}><img src={clearIcon} alt=""/></button>{/if}
</div>
