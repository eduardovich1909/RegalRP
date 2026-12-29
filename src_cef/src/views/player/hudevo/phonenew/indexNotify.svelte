<script>
    import { fly } from 'svelte/transition';
    import { serverDateTime } from 'store/server';
    import { TimeFormat } from 'api/moment';
    import { executeClientAsync } from 'api/rage';
    import Notification from './notification.svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    let {phoneNotification,isHudNewPhone}=$props();
    const wallpapers=Array.from({length:6},(_,i)=>document.cloud+`img/iphone/wallpapers/${i+1}.svg`);
    let background=$state(wallpapers[0]);
    executeClientAsync('phone.settings.wallpaper').then(value=>{if(wallpapers.includes(value))background=value;}).catch(()=>{});
</script>
<div id="newphone" class="notif regal-lockscreen" in:fly={{y:200,duration:100}} out:fly={{y:200,duration:isHudNewPhone?0:100}}>
    <div class="newphone__image">
        <div class="newphone__background over-hiden lock-background" style:background-image={`linear-gradient(180deg,rgba(13,15,20,.62),rgba(9,12,16,.22)), url(${JSON.stringify(background)})`}>
            <div class="lock-clock"><span>{TimeFormat($serverDateTime,'dddd, D MMMM')}</span><strong>{TimeFormat($serverDateTime,'H:mm')}</strong></div>
        </div>
        {#if phoneNotification}<Notification {phoneNotification}/>{/if}
    </div>
</div>
<style>
    #newphone.regal-lockscreen{bottom:calc(-375 / 1080 * 100vh);pointer-events:none;}
    .lock-background{background-size:cover;background-position:center;font-family:Inter,Arial,sans-serif;color:#fff;}
    .lock-clock{display:flex;flex-direction:column;align-items:center;padding-top:calc(44 / 1080 * 100vh);gap:calc(3 / 1080 * 100vh);}
    .lock-clock span{font-size:calc(12 / 1080 * 100vh);font-weight:500;color:#e3e3e5;}
    .lock-clock strong{font-size:calc(48 / 1080 * 100vh);line-height:1.2;font-weight:600;letter-spacing:-.04em;}
    #newphone.regal-lockscreen :global(.regal-notification){top:calc(143 / 1080 * 100vh);}
</style>
