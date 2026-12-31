<script>
    // Legacy select-only entry point shares the same cancellation, validation,
    // and current character snapshot as the live attachment picker.
    import Picker from './popup.svelte';
</script>
<Picker selectOnly={true}/>
