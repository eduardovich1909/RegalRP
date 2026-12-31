<script>
    import './main.sass'
    import '@/views/assets/fonts/regal-inter/font.sass';
    import { translateText } from 'lang'
    import { onMount, onDestroy } from 'svelte'

    export let popupData;
    import router from "router";
    import { executeClient } from "api/rage";

    const onClose = () => {
        executeClient ("camera.close")
    }

    const onScreen = () => {
        executeClient ("camera.screen")
    }

    const onKeyUp = (event) => {
        if (!$router.opacity)
            return;
        const { keyCode } = event;

        if (keyCode == 13)
            onScreen ()

        if (keyCode == 27)
            onClose ()
    }

    const updateCameraClose = (isScreen) => {
        if(isScreen===true)window.regalCameraCaptureBegin?.();
        if (typeof popupData === "function")
            popupData (isScreen);

        window.router.setPopUp()
    }

    let cameraData = {
        timeCycle: `Фильтр (1)`,
        animName: "",
        emotion: `Эмоция (1)`,
        isPhoneThisFrame: false,
        isFreeMode: false,
        isDofEnabled: true,
    };
    
    const onCameraUpdate = (json) => {
        cameraData = JSON.parse(json);
    }

    onMount(() => {
        window.events.addEvent("camera.close", updateCameraClose);
        window.events.addEvent("camera.update", onCameraUpdate);
    });

    onDestroy(() => {
        window.events.removeEvent("camera.close", updateCameraClose);
        window.events.removeEvent("camera.update", onCameraUpdate);
    });
</script>

<svelte:window on:keyup={onKeyUp} />

<div id="photo" class="regal-camera">
    <div class="camera-viewfinder" aria-hidden="true">
        <i class="camera-corner tl"></i><i class="camera-corner tr"></i>
        <i class="camera-corner bl"></i><i class="camera-corner br"></i>
        <i class="camera-grid vertical first"></i><i class="camera-grid vertical second"></i>
        <i class="camera-grid horizontal first"></i><i class="camera-grid horizontal second"></i>
    </div>
    <div class="camera-top">
        {#if cameraData.isDofEnabled || cameraData.isPhoneThisFrame}
            <div class="camera-hint"><kbd>↑</kbd><span>{translateText('popups', 'Вид')}</span></div>
        {/if}
        <div class="camera-hint"><kbd>ESC</kbd><span>{translateText('popups', 'Назад')}</span></div>
    </div>
    <div class="camera-bottom">
        <div class="camera-hints left">
            <div class="camera-hint"><kbd>W</kbd><kbd>S</kbd><span>{cameraData.timeCycle}</span></div>
            {#if cameraData.isPhoneThisFrame}
                <div class="camera-hint"><kbd>A</kbd><kbd>D</kbd><span>{translateText('popups', 'Смена действия')}</span></div>
                <div class="camera-hint"><kbd>SHIFT</kbd><span>{cameraData.animName}</span></div>
                <div class="camera-hint"><kbd>Q</kbd><kbd>E</kbd><span>{cameraData.emotion}</span></div>
            {/if}
        </div>
        <div class="camera-capture">
            <div class="camera-shutter" aria-hidden="true"></div>
            <div class="camera-hint"><kbd>ENTER</kbd><span>{translateText('popups', 'Фото')}</span></div>
        </div>
        <div class="camera-hints right">
            {#if cameraData.isPhoneThisFrame}
                <div class="camera-hint"><kbd>V</kbd><span>{translateText('popups', 'Боке')}</span></div>
                <div class="camera-hint"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="7" y="2" width="10" height="20" rx="5"/><path d="M12 2v9H7"/></svg><span>{translateText('popups', 'Ракурс')}</span></div>
                <div class="camera-hint"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="7" y="2" width="10" height="20" rx="5"/><path d="M12 2v9h5"/></svg><span>{translateText('popups', 'Профиль')}</span></div>
            {:else}
                <div class="camera-hint"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="7" y="2" width="10" height="20" rx="5"/><path d="M12 5v5"/></svg><span>{translateText('popups', 'Зум')}</span></div>
            {/if}
        </div>
    </div>
</div>
