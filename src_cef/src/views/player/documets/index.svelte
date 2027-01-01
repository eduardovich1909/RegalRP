<script>
    import { translateText } from 'lang'
    import { executeClient } from 'api/rage'
    import { onMount } from 'svelte'
    import { onDestroy } from 'svelte'
    import './css/main.sass';
    import './fontlicenses/style.css';
    export let viewData;

/*     let viewData = {
            page: "lsnews",
            data: {
                gender: "Мужской",
                name: "Vitaliy",
                surname: "Zdobich",
                dateReg: "12.05.19",
                cardNO: "2281337",
                lic: [
                    true,
                    false,
                    false,
                    false,
                    true,
                    true,
                    false,
                    true,
                    true
                ]
            }
        }
 */
    let closeTimer = null;

    import army from './army/index.svelte';
    import ems from './ems/index.svelte';
    import fib from './fib/index.svelte';
    import fibbadge from './fibbadge/index.svelte';
    import lspdbadge from './lspdbadge/index.svelte';
    import goverment from './goverment/index.svelte';
    import lsnews from './lsnews/index.svelte';
    import lspd from './lspd/index.svelte';
    import msc from './msc/index.svelte';
    import passport from './passport/index.svelte';
    
    const Views = {
        army,
        ems,
        fib,
        goverment,
        lsnews,
        lspd,
        msc,
        passport,
        fibbadge,
        lspdbadge,
    }

    const HideDocs = () => {
        if (closeTimer !== null) {
            clearTimeout(closeTimer);
            closeTimer = null;
            executeClient ('dochide');
        }
    }

    onMount(() => {
		closeTimer = setTimeout(HideDocs, 10000);
    });

    onDestroy(() => {
        if (closeTimer !== null) clearTimeout(closeTimer);
    });
    function handleKeyUp(event){
        const { keyCode } = event;
        switch (keyCode) {
            case 27: // esc
            HideDocs();
                break;
        }
    }
</script>
<svelte:window on:keyup={handleKeyUp} />
<div class="container_cards">
    <div class="box-column" class:regal-passport-shell={viewData.page === "passport"}>
        {#if viewData.page === "passport"}
            <button type="button" class="regal-passport-close" aria-label="Закрыть" on:click={HideDocs}>ESC</button>
        {:else}
        <div class="newproject__buttonblock" on:click={()=> HideDocs()}>
            <div class="newproject__button">ESC</div>
            <div>{translateText('player', 'Закрыть')}</div>
        </div>
        {/if}
        <svelte:component this={Views[viewData.page]} {...viewData.data} />
    </div>
</div>
<style>
    .regal-passport-shell {position:relative;}
    .regal-passport-close {position:absolute;right:0;top:clamp(-58px,-3.02vw,-37px);width:clamp(52px,4.22vw,81px);height:clamp(26px,2.03vw,39px);border:0;border-radius:7px;background:#252528;color:#f4f4f5;font:700 clamp(12px,.885vw,17px) 'Regal Inter',Inter,Arial,sans-serif;cursor:pointer;}
    .regal-passport-close:focus-visible {outline:2px solid #fff;outline-offset:2px;}
</style>
