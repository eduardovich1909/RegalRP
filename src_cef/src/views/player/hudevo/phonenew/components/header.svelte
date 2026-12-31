<script>
    import { serverDateTime } from 'store/server';
    import { TimeFormat } from 'api/moment';
    import { charSim } from 'store/chars';
    import { currentPage } from '../stores';
    export let light=undefined;
    $: whiteText=light??['mainmenu','lockscreen','callView','camera','weather','radio','call','messages','settings','cars'].includes($currentPage);
</script>
<div class="newphone__header regal-status-bar" class:regal-white={whiteText}>
    <span class="regal-status-time">{TimeFormat($serverDateTime,'H:mm')}</span>
    <span class="newphone__header_image regal-island" aria-hidden="true"><i></i></span>
    <span class="regal-status-right" aria-label={$charSim===-1?'Нет SIM-карты':'Мобильная сеть'}>
        {#if $charSim===-1}<span class="regal-no-sim">Нет SIM</span>{:else}
            <svg viewBox="0 0 18 12" fill="currentColor" aria-hidden="true"><rect x="1" y="8" width="2.6" height="3" rx=".5"/><rect x="5.5" y="6" width="2.6" height="5" rx=".5"/><rect x="10" y="3" width="2.6" height="8" rx=".5"/><rect x="14.5" y="1" width="2.6" height="10" rx=".5"/></svg>
        {/if}
        <svg viewBox="0 0 22 12" aria-hidden="true"><rect x="1" y="1" width="17.5" height="10" rx="2.1" fill="none" stroke="currentColor" stroke-opacity=".5"/><rect x="2.7" y="2.8" width="14.1" height="6.4" rx="1" fill="currentColor"/><rect x="19.8" y="4.3" width="1.5" height="3.4" rx=".7" fill="currentColor" opacity=".7"/></svg>
    </span>
</div>
