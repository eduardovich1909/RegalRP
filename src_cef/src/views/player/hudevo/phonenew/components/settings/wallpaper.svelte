<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { fade } from 'svelte/transition'
    import { charUUID } from 'store/chars';
    import { usePhoneWallpaper } from '../../wallpaper-session.js';
    import { onDestroy } from 'svelte';

    export let onSelectedView;

    const {options: wallpapers, background, commit} = usePhoneWallpaper();
    let draft = null, draftActor = null;
    $: selectWallpaper = draft !== null && draftActor === $charUUID ? draft : $background;

    const onSelectWallpaper = (url) => {
        draft = url;
        draftActor = $charUUID;
    };

    onDestroy(() => {
        if (draft !== null) commit(draft, draftActor);
    });

</script>
<div class="newphone__settings_flex newphone__project_padding16" in:fade>
    <div class="box-flex" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectedView(null)}>
        <div class="phoneicons-Vector-Stroke"></div>
        <div>{translateText('player2', 'Назад')}</div>
    </div>
    <div>{translateText('player2', 'Обои')}</div>
    <div class="box-flex"></div>
</div>
<div class="newphone__settings_imagesselect n-p">
    {#each wallpapers as url, wallpaperIndex}
    <div class="newphone__settings_imageselector" style="background-image: url({url});" class:active={selectWallpaper === url} role="button" tabindex="0" data-keyboard-control aria-label={"Обои " + (wallpaperIndex + 1)} aria-pressed={selectWallpaper === url} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectWallpaper(url)}>
    </div>
    {/each}
</div>