<script>
    import CameraArt from '../assets/images/regal-camera.svg';
    import PhoneArt from '../assets/images/regal-phone.svg';
    import MessagesArt from '../assets/images/regal-messages.svg';
    import SettingsArt from '../assets/images/regal-settings.svg';
    import AutoPlusArt from '../assets/images/regal-autoplus.svg';
    import WeatherArt from '../assets/images/regal-weather.svg';
    import PhotosArt from '../assets/images/regal-photos.svg';
    import FleecaArt from '../assets/images/regal-fleeca.svg';
    import PropertyArt from '../assets/images/regal-property.svg';
    const approvedIcons = {camera:CameraArt,call:PhoneArt,messages:MessagesArt,settings:SettingsArt,cars:AutoPlusArt,weather:WeatherArt,gallery:PhotosArt,bank:FleecaArt,property:PropertyArt};
    export let app = 'settings';
    const palette = {
        cars:'#136FE3', bank:'#267B54', radio:'#FFFFFF', news:'#D6293E', taxi:'#F9CB3B',
        camera:'#CFD3DB', gallery:'#FFFFFF', maps:'#EBF0E9', weather:'#3985E6',
        property:'#327A74', trucker:'#2C536B', mech:'#14171D', forbes:'#22272F',
        auction:'#984D38', gift:'#D6293E', tinder:'#E94C73', call:'#24B65A',
        messages:'#28B960', contacts:'#D5D7DF', settings:'#D4D5DA'
    };
    $: color = ['radio','gallery','maps','camera','taxi','contacts','settings'].includes(app) ? '#20262E' : '#FFFFFF';
</script>
<div class="regal-app-icon" style:background={approvedIcons[app] ? 'transparent' : palette[app] || '#22272F'} style:color={color} aria-hidden="true">
    {#if approvedIcons[app]}
        <img class="regal-approved-icon" src={approvedIcons[app]} alt="">
    {:else if app === 'cars'}
        <span class="auto-logo">A<span>+</span></span>
    {:else if app === 'bank'}
        <svg viewBox="0 0 32 32" fill="currentColor" aria-hidden="true"><path d="M16 3 3 10v3h26v-3L16 3ZM6 15h4v11H6zm8 0h4v11h-4zm8 0h4v11h-4zM3 27h26v3H3z"/></svg>
    {:else if app === 'news'}
        <span class="news-logo">WEAZEL<br/>NEWS</span>
    {:else}
        <svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="2.15" stroke-linecap="round" stroke-linejoin="round" focusable="false">
            {#if app === 'call'}<path fill="currentColor" stroke="none" d="M7.4 4.4c1.4-.8 2.8-.2 3.5 1l2.4 4.3c.4.8.2 1.8-.5 2.4l-2.2 2c1.7 3.4 4 5.7 7.4 7.4l2-2.2c.6-.7 1.6-.9 2.4-.5l4.3 2.4c1.2.7 1.8 2.1 1 3.5-1.6 2.8-4.1 3.2-6.3 2.8C12.8 25.9 6.1 19.2 4.5 10.6 4.1 8.4 4.6 6 7.4 4.4Z"/>
            {:else if app === 'messages'}<path fill="currentColor" stroke="none" d="M16 4C8.6 4 3 8.6 3 14.4c0 3.4 2 6.3 5.1 8.1L6.5 28l6.9-3.1c.9.2 1.8.3 2.6.3 7.4 0 13-4.6 13-10.7C29 8.6 23.4 4 16 4Z"/>
            {:else if app === 'contacts'}<circle cx="16" cy="12" r="5" fill="#6F7888" stroke="none"/><path d="M6 27v-3c0-4 4.5-6 10-6s10 2 10 6v3" fill="#6F7888" stroke="none"/><circle cx="16" cy="16" r="13"/>
            {:else if app === 'settings'}<circle cx="16" cy="16" r="10"/><circle cx="16" cy="16" r="5"/><path d="M16 2v4M16 26v4M2 16h4M26 16h4M6.1 6.1l3 3m13.8 13.8 3 3m0-19.8-3 3M9.1 22.9l-3 3"/>
            {:else if app === 'camera'}<path d="M4 10h6l2-3h8l2 3h6v17H4z" fill="#20262E" stroke="none"/><circle cx="16" cy="18" r="6" stroke="#E4E6EA"/><circle cx="25" cy="13" r="1" fill="#E4E6EA" stroke="none"/>
            {:else if app === 'gallery'}<g stroke="none"><circle cx="16" cy="8" r="6" fill="#EAC644"/><circle cx="23" cy="12" r="6" fill="#EC7C44"/><circle cx="23" cy="20" r="6" fill="#D95C83"/><circle cx="16" cy="24" r="6" fill="#8078C3"/><circle cx="9" cy="20" r="6" fill="#5499D0"/><circle cx="9" cy="12" r="6" fill="#65B392"/><circle cx="16" cy="16" r="4" fill="#F5E9EE"/></g>
            {:else if app === 'maps'}<path d="M2 7l9-4 10 4 9-4v22l-9 4-10-4-9 4z" fill="#D5DFCA" stroke="#A8B5A7"/><path d="M11 3v22M21 7v22M2 20 29 9" stroke="#fff"/><path d="M16 24l-4-9 12-5-8 14z" fill="#2879E6" stroke="none"/>
            {:else if app === 'weather'}<circle cx="12" cy="12" r="6" fill="#F7D45B" stroke="none"/><path d="M9 24h15a5 5 0 1 0-1-10 7 7 0 0 0-12 3 4 4 0 1 0-2 7z" fill="#fff" stroke="none"/>
            {:else if app === 'radio'}<path d="M13 24V8l14-4v16" stroke="#9D4FC4" stroke-width="3"/><ellipse cx="9" cy="25" rx="5" ry="3.5" fill="#9D4FC4" stroke="none"/><ellipse cx="23" cy="21" rx="5" ry="3.5" fill="#9D4FC4" stroke="none"/>
            {:else if app === 'taxi'}<path d="M5 8h6v6H5zm11 0h6v6h-6zM10 14h6v6h-6zm11 0h6v6h-6zM5 20h6v6H5zm11 0h6v6h-6z" fill="#20262E" stroke="none"/>
            {:else if app === 'property'}<path d="M3 15 16 4l13 11M6 13v15h20V13M13 28V18h6v10"/>
            {:else if app === 'trucker'}<path d="M3 8h16v16H3zM19 13h7l4 5v6H19"/><circle cx="9" cy="25" r="3" fill="#2C536B"/><circle cx="25" cy="25" r="3" fill="#2C536B"/>
            {:else if app === 'mech'}<path d="M25 5a8 8 0 0 0-10 10L4 26l3 3 11-11A8 8 0 0 0 28 8l-5 5-4-4z" fill="currentColor" stroke="none"/>
            {:else if app === 'forbes'}<path d="M6 27V18h5v9M14 27V12h5v15M22 27V5h5v22M3 28h27"/>
            {:else if app === 'auction'}<path d="m5 7 7-5 10 13-7 5zM17 16l12 12M4 28h14" stroke-width="3"/>
            {:else if app === 'gift'}<rect x="4" y="12" width="24" height="6" rx="1"/><path d="M6 18v12h20V18M16 12v18M16 12C3 11 8 1 13 5l3 7Zm0 0C29 11 24 1 19 5l-3 7Z"/>
            {:else if app === 'tinder'}<path d="M16 3c3 7 10 10 10 16a10 10 0 0 1-20 0c0-4 2-7 5-9-.5 6 2 7 4 7 2-5 1-9 1-14Z" fill="#fff" stroke="none"/>
            {:else}<circle cx="16" cy="16" r="10"/>{/if}
        </svg>
    {/if}
</div>
<style>
    .regal-app-icon{width:min(calc(48 / 1080 * 100vh),calc(48 / 1920 * 100vw));height:min(calc(48 / 1080 * 100vh),calc(48 / 1920 * 100vw));border-radius:calc(12 / 1080 * 100vh);display:grid;place-items:center;overflow:hidden;flex:none;}
    svg{width:61%;height:61%;}
    .regal-approved-icon{width:100%;height:100%;object-fit:contain;display:block;}
    .auto-logo{font-size:calc(30 / 1080 * 100vh);font-weight:700;letter-spacing:-.12em;line-height:1;font-style:italic;transform:translateX(-1px)}
    .auto-logo span{font-size:.64em;vertical-align:baseline}
    .news-logo{font-size:calc(10 / 1080 * 100vh);text-align:center;line-height:1.04;font-weight:700;letter-spacing:-.035em;}
</style>
