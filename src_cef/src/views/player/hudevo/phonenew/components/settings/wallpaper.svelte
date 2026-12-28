<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { fade } from 'svelte/transition'
    import { executeClientAsyncToGroup, executeClientToGroup } from 'api/rage';

    export let onSelectedView;

    const wallpapers = Array.from({length:6}, (_, i) => document.cloud + `img/iphone/wallpapers/${i+1}.svg`);

    let selectWallpaper = wallpapers[0]
    let defaultWallpaper = wallpapers[0]

    executeClientAsyncToGroup("settings.wallpaper").then((result) => {
        selectWallpaper = wallpapers.includes(result) ? result : wallpapers[0];
        defaultWallpaper = selectWallpaper;
    });

    const onSelectWallpaper = (url) => {
        selectWallpaper = url
    }

    import { onDestroy } from 'svelte'
    onDestroy(() => {
        if (defaultWallpaper !== selectWallpaper)
            executeClientToGroup("settings.wallpaper", selectWallpaper)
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