<script>
    import { onMount, tick } from "svelte";
    import {get} from 'svelte/store';
    import router from 'router';
    import {displayLink} from 'api/phone-gallery.mjs';
    import {executeClient, executeClientToGroup} from "api/rage";
    import Loader from './../loader.svelte'

    onMount(() => {
        const phoneClass = document.querySelector('.newphone__image');
        phoneClass?.classList.add('phone__camera');
        let disposed = false, staged=false, launched=false;

        const timer = setTimeout(async () => {
            if (disposed) return;
            window.router.setPopUp("PopupCamera", updateCameraLink);staged=true;
            // The popup must mount its close/update listeners before native open.
            await tick();
            if (disposed) return;
            launched=true;executeClient("camera.open", true, true);
            phoneClass?.classList.remove('phone__camera');
        }, 150);

        return () => {
            disposed = true;
            clearTimeout(timer);
            if(staged&&!launched&&get(router).popupData===updateCameraLink&&get(router).popup==='PopupCamera')window.router.setPopUp();
            phoneClass?.classList.remove('phone__camera');
        };
    });

    import { currentPage } from "@/views/player/hudevo/phonenew/stores";

    const updateCameraLink = (link) => {
        if (typeof link === 'string') {
            if(displayLink(link))executeClientToGroup('addGallery',link);
            currentPage.set('mainmenu');
        } else if (!link)currentPage.set('mainmenu');
    }

    import { addListernEvent } from 'api/functions';
    addListernEvent ("cameraLink", updateCameraLink)

</script>

<Loader />