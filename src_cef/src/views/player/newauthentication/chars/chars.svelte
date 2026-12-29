<script>
    import { selectType, settings, selectIndex, selectChar } from './store.js';
    import List from './list/index.svelte';
    import Create from './create/index.svelte';
    import Spawn from './spawn/index.svelte';
    import Buy from './buy/index.svelte';
    import CharacterDetails from './selection.svelte';

    let showSpawn = false;
    let lastSelected = -1;
    $: if ($selectIndex !== lastSelected) {
        lastSelected = $selectIndex;
        showSpawn = false;
    }
</script>

<List />
{#if $selectType === settings.create && $selectIndex >= 0}
    {#key $selectIndex}<Create />{/key}
{:else if $selectType === settings.char && $selectChar?.Data}
    {#if showSpawn}
        <Spawn onBack={() => showSpawn=false}/>
    {:else}
        <CharacterDetails onContinue={() => showSpawn=true}/>
    {/if}
{:else if $selectType === settings.buy}
    <Buy />
{/if}
