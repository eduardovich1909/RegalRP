<script>
    import { selectChar } from './../store.js';
    import Spawn from './spawn.svelte';
    export let onBack;
</script>
{#if $selectChar?.Data}<Spawn {...$selectChar.Data} isBan={$selectChar.ban} {onBack}/>{/if}
