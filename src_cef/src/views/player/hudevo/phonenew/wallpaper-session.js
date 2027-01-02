import { getContext, setContext, onDestroy } from 'svelte';
import { writable, get } from 'svelte/store';
import { charUUID } from 'store/chars';
import { executeClientAsync, executeClient } from 'api/rage';
import { createWallpaperSession } from 'api/phone-wallpaper.mjs';

const sessionKey = Symbol('regal-phone-wallpaper');

export function providePhoneWallpaper() {
    const options = Array.from({length: 7}, (_, i) => document.cloud + `img/iphone/wallpapers/${i+1}.svg`);
    const background = writable(options[0]);
    const session = createWallpaperSession(options, {
        read: () => executeClientAsync('phone.settings.wallpaper'),
        write: value => executeClient('client.phone.settings.wallpaper', value),
        currentActor: () => get(charUUID),
        publish: value => background.set(value)
    });
    setContext(sessionKey, {options, background, commit: session.commit, ensure: session.ensure});
    const unsubscribe = charUUID.subscribe(session.setActor);
    onDestroy(() => {unsubscribe(); session.close();});
}

export function usePhoneWallpaper() {
    const context = getContext(sessionKey);
    context.ensure();
    return context;
}
