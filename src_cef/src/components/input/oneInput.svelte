<script>
    export let placeholder;
    export let type;
    export let setValue;
    export let value;
    export let cl;
    import { isInput } from '@/views/player/newauthentication/store.js';

    let TextInput;

    let focusInput = false;

    const onFuncFocus = () => {
        focusInput = true;
        isInput.set(true);
    }

    const onFuncBlur = () => {
        focusInput = false;
        isInput.set(false);
    }
</script>

    {#if type === "password"}
    <input
        type="password"
        bind:value={value}
        bind:this={TextInput}
        oninput={(event) => {if (setValue) setValue (event.target.value)}}
        placeholder={placeholder}
        aria-label={placeholder}
        class={cl}
        onfocus={ onFuncFocus }
        onblur={ onFuncBlur } />
    {:else}
    <input
        type="text"
        bind:value={value}
        bind:this={TextInput}
        oninput={(event) => {if (setValue) setValue (event.target.value)}}
        placeholder={placeholder}
        aria-label={placeholder}
        class={cl}
        onfocus={ onFuncFocus }
        onblur={ onFuncBlur } />
    {/if}