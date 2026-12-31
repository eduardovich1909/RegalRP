<script>
    import './main.sass';
    import './regal.css';
    import Everyday from './everyday.svelte';

    // Replenishment rewards are deliberately not reachable from F2.
    // Their server and client payment contracts remain untouched.
    let isLoad = false;
    const onSetLoad = (toggled) => { isLoad = toggled; };
</script>

<div id="rewardslist" class="regal-reward-layout" aria-busy={isLoad}>
    <Everyday {onSetLoad}/>
</div>
