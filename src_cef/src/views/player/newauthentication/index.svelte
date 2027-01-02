<script>
    import { translateText } from 'lang'
    import './fonts/auth/auth.css';
    import './main.sass';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './regal-onboarding.css';

	import Start from './start/index.svelte';
	import Chars from './chars/index.svelte';

    const Views = {
        Start,
        Chars
    }

    let SelectViews = "Start";

    const OnSelectViews = (view) => {
        if (SelectViews === view)
            return;
        
        SelectViews = view;
    }

    import { onMount, onDestroy } from 'svelte'
    import { addListernEvent } from "api/functions";
    import { authQueueText } from "./store.js";

    onMount(() => {
        window.events.addEvent("cef.authentication.setView", OnSelectViews);
    });

    onDestroy(() => {
        window.events.removeEvent("cef.authentication.setView", OnSelectViews);
        authQueueText.set(false);
    });

    addListernEvent ("queueText", (text) => {
        authQueueText.set(text);
    })
</script>


{#if $authQueueText}
    <div class="newauthentication__popup regal-queue">
        <div class="regal-verification-card"><div class="regal-auth-eyebrow">REGAL RP</div><div class="newauthentication__popup_title">{translateText('player2', 'Вы находитесь в очереди')}</div>
        <div class="newauthentication__popup_subtitle">{$authQueueText}</div>
        <div class="regal-queue-spinner" aria-hidden="true"></div></div>
    </div>
{:else}
<svelte:component this={Views[SelectViews]} />
{/if}