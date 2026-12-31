<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { charWorkID } from 'store/chars';
    import Header from './header.svelte';
    import AppIcon from './appicon.svelte';
    import WeatherWidget from './weather/widget.svelte';
    import { currentPage, selectNumber } from '../stores';
    import { currentView } from './calls/stores';
    import { fade } from 'svelte/transition';
    import { onMessage } from '../data';
    import {executeClientAsyncToGroup, executeClientToGroup} from 'api/rage';

    const apps=[
        {name:'Auto Plus',label:'Транспорт',key:'cars',link:'cars'},
        {name:'Радио',key:'radio',link:'radio'},
        {name:'Weazel News',key:'news',link:'news'},
        {name:'Такси',key:'taxi',link:'taxi'},
        {name:'Контакты',key:'contacts',link:'contacts'},
        {name:'Фото',label:'Галерея',key:'gallery',link:'gallery'},
        {name:'Погода',key:'weather',link:'weather'},
        {name:'Банк',key:'bank',link:'bank'},
        {name:'Имущество',key:'property',link:'property'},
        {name:'Механик',key:'mech',link:'mech'},
        {name:'Forbes',key:'forbes',link:'forbes'},
        {name:'Аукцион',key:'auction',link:'auction'},
        {name:'Подарок',key:'gift',link:101},
        {name:'Tinder',key:'tinder',link:'tinder'},
        {name:'Развозчик',key:'trucker',link:'trucker',jobId:6}
    ];
    const dock=[
        {name:'Телефон',key:'call',link:'call'},
        {name:'Сообщения',key:'messages',link:'messages'},
        {name:'Камера',key:'camera',link:'camera'},
        {name:'Настройки',key:'settings',link:'settings'}
    ];

    const onSelectPage = (pageName) => {
        if(typeof pageName==='number'){
            onMessage(pageName);executeClientToGroup('messageDefault',pageName);return;
        }
        if(pageName==='call'||pageName==='contacts'){
            selectNumber.set(null);currentView.set(pageName==='contacts'?'contacts':'recent');currentPage.set('call');return;
        }
        if(pageName==='camera'){
            executeClientAsyncToGroup('getGallery').then(result=>{
                let photos;try{photos=JSON.parse(result);}catch{}
                if(!Array.isArray(photos)){window.notificationAdd(4,9,'Галерея ещё не загружена. Попробуйте снова.',3000);return;}
                if(photos.length>=25){
                    currentPage.set('gallery');
                    window.notificationAdd(4,9,'На телефоне закончилось место, сначала удалите фотографии',3000);
                }else currentPage.set('camera');
            }).catch(()=>{});return;
        }
        currentPage.set(pageName);
    };
    const wallpapers=Array.from({length:7},(_,i)=>document.cloud+`img/iphone/wallpapers/${i+1}.svg`);
    let background=wallpapers[0];
    executeClientAsyncToGroup('settings.wallpaper').then(value=>{if(wallpapers.includes(value))background=value;}).catch(()=>{});
</script>

<div class="newphone__background regal-phone-home" in:fade={{duration:160}} style:background-image={`url(${JSON.stringify(background)})`}>
    <Header light={true}/>
    <WeatherWidget />
    <div class="regal-app-grid" aria-label="Приложения телефона">
        {#each apps as app (app.key)}
            {#if app.jobId===undefined||app.jobId===$charWorkID}
                <button type="button" class="regal-app-button" aria-label={app.label||app.name} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectPage(app.link)}>
                    <AppIcon app={app.key}/>
                    <span>{app.name}</span>
                </button>
            {/if}
        {/each}
    </div>
    <div class="regal-phone-dock" aria-label="Избранные приложения">
        {#each dock as app (app.key)}
            <button type="button" class="regal-app-button" aria-label={app.name} title={app.name} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>onSelectPage(app.link)}>
                <AppIcon app={app.key}/>
            </button>
        {/each}
    </div>
    <div class="regal-home-indicator" aria-hidden="true"></div>
</div>
