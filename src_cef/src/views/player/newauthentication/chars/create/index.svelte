<script>
    import { translateText } from 'lang'
    export let isSendCreator = false;
    import { executeClient } from 'api/rage'
    import { gender, FirstName, LastName } from 'store/customization';
    import { selectIndex } from './../store.js';
    import Appearance from './elements/appearance/index.svelte';
    import Characteristics from './elements/characteristics/index.svelte';
    import Info from './elements/info/index.svelte';
    import Clothes from './elements/clothes/index.svelte';
    import CreateNewCustomization from 'store/random/index.js'
    import { validate } from 'api/validation';
    import PopupConfirm from '../../confirm/index.svelte';

    let elemetsId = 0;

    const elemetsSettings = [
        {elemets: Info, "title": translateText('player2', 'Наследственность'),"icon": "auth-hzcheeto", desc: translateText('player2', 'Выберите родителей своего персонажа, схожесть с одним из них и желаемый тон кожи.')},
        {elemets: Characteristics, "title": translateText('player2', 'Лицо'),"icon": "auth-smile", desc: translateText('player2', 'Настройте лицо своему персонажу максимально подробно: от лба и до формы подбородка!')},
        {elemets: Appearance, "title": translateText('player2', 'Особенности'),"icon": "auth-brush", desc: translateText('player2', 'Украсьте своего персонажа уникальными особенностями, подобрав цвет глаз, наличие веснушек, брови и не только!')},
        {elemets: Clothes, "title": translateText('player2', 'Комплекты одежды'),"icon": "auth-shirt", desc: 'Выберите головной убор, верхнюю и нижнюю одежду, обувь.'},
        //{elemets: <ExportChar />, "title": "Эскпорт персонажа","icon": "character-file-chart", desc: "Тут вы можете выбрать Пол,Цвет кожи своему персонажу"}
    ];

    const onSelectCategory = (index) => {
        elemetsId = index;
        executeClient ("client.characters.customization.updateCam", "hat");
    }

    const MouseUse = (toggled) => {
        executeClient ("client.camera.toggled", toggled);
    }

    let isCreate = false;

    const onCreate = () => {
        if (isCreate)  
            return;
        if (!isSendCreator) {
            let check;

            check = validate("name", $FirstName);
            if(!check.valid) {
                window.notificationAdd(4, 9, check.text, 3000);
                return;
            }

            check = validate("surname", $LastName);
            if(!check.valid) {
                window.notificationAdd(4, 9, check.text, 3000);
                return;
            }
        }
        isCreate = true;
        executeClient ('client.characters.customization.create', isSendCreator ? 0 : $selectIndex, $FirstName, $LastName, $gender);
    }

    let enterPressed=false;
    const onKeyDown=event=>{
        if(!event.repeat && event.keyCode === 13 && !isPopupConfirmed && !(event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select"))) enterPressed=true;
    };
    const onKeyUp = event => {
        if(event.keyCode!==13)return;
        const armed=enterPressed;enterPressed=false;
        if(armed && !isPopupConfirmed && !(event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select"))) onCreate();
    };

    const onError = (text) => {
        isCreate = false;
        window.notificationAdd(4, 9, text, 3000);
    }

    window.events.addEvent("cef.customization.error", onError);

    import { onDestroy } from 'svelte'
    onDestroy(() => {
        window.events.removeEvent("cef.customization.error", onError);
    });

    let isPopupConfirmed = false;

    const onClickRandom = () => {
        CreateNewCustomization ($gender);
        onPopupToogle()
    }

    const onPopupToogle = () => {
        isPopupConfirmed = !isPopupConfirmed;
    }

</script>

<svelte:window onkeydown={onKeyDown} onkeyup={onKeyUp} onblur={()=>enterPressed=false}/>
{#if isPopupConfirmed}
    <PopupConfirm {onClickRandom} {onPopupToogle}/>
{/if}
<section class="regal-editor" aria-label="Редактор внешности" onmouseenter={() => MouseUse(false)} onmouseleave={() => MouseUse(true)}>
    <div class="regal-editor-title">
        <div><div class="regal-auth-eyebrow">СОЗДАНИЕ ПЕРСОНАЖА</div><h2>Редактор внешности</h2></div>
        <span class="regal-editor-step">{elemetsId + 1} / {elemetsSettings.length}</span>
    </div>
    <div class="regal-editor-tabs">
        {#each elemetsSettings as item, index}
            <button type="button" class:active={elemetsId === index} aria-pressed={elemetsId === index} onclick={() => onSelectCategory(index)}><span class={item.icon} aria-hidden="true"></span>{item.title === 'Комплекты одежды' ? 'Одежда' : item.title}</button>
        {/each}
    </div>
    <div class="regal-editor-section">
        <h3>{elemetsSettings[elemetsId].title}</h3>
        <p>{elemetsSettings[elemetsId].desc}</p>
        <div class="regal-editor-controls">
            <svelte:component this={elemetsSettings[elemetsId].elemets}/>
        </div>
    </div>
    <footer class="regal-editor-footer">
        <button type="button" class="regal-auth-quiet" onclick={() => isPopupConfirmed=true}>⚄ Случайная внешность</button>
        <button type="button" class="regal-auth-primary" onclick={onCreate} disabled={isCreate}>{isCreate ? "Создание…" : (isSendCreator ? "Сохранить внешность" : "Создать персонажа")} <span>→</span></button>
    </footer>
</section>
<div class="regal-character-camera-hint"><span>Внешность в реальном времени</span><span>Изменения отображаются на персонаже</span></div>
