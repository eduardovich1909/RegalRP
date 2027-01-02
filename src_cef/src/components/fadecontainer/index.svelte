<script>
	import { fade } from 'svelte/transition';
    import './main.sass'
    let inDuration = 0;
    let outDuration = 0;
    let visible = true;
    let textInfo = true;
    let startupPending = true;

    window.FadeScreen = (toggled, speed) => {
        startupPending = false;
        visible = toggled;
        if (toggled) inDuration = speed / 3;
        else outDuration = speed / 3;
        
        if (!visible && textInfo) {
            textInfo = false;
        }
    }

    // Only the initial connection overlay belongs to auth startup. An
    // explicit game fade (including a character/spawn load) takes priority.
    window.finishAuthStartup = () => {
        if (startupPending)
            window.FadeScreen(false, 300); // existing speed / 3 = 100ms
    };
</script>
{#if visible}
<div id="fadecontainer" in:fade={{duration: inDuration}} out:fade={{duration: outDuration}}>
    <div class="box-logo"></div>
    <div class="pointBlock__circle"></div>
    {#if textInfo}
    <div class="text-info" out:fade={{duration: outDuration}}>Подсказка...<br/>
        Если вы видите данное сообщение - значит, у вас происходит<br/>
        подключение к серверу. Ожидайте, не сворачивая игру!</div>
    {/if}
</div>
{/if}