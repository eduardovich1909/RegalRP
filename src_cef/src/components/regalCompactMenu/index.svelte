<script>
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './compact-menu.css';
    export let id='';
    export let title='';
    export let label='';
    export let wide=false;
    export let onClose=()=>{};
    export let onCloseFocus=()=>{};
    export let closeSelected=false;
</script>
<section class="regal-compact-menu" class:wide {id} aria-label={label||title}>
    <header class="regal-compact-header">
        <div>{#if label}<span>{label}</span>{/if}<h2>{title}</h2></div>
        <button type="button" class="regal-compact-close" class:selected={closeSelected} aria-label="Закрыть" title="Закрыть" onclick={onClose} onfocus={onCloseFocus}>
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"/></svg>
        </button>
    </header>
    <div class="regal-compact-body"><slot/></div>
</section>
