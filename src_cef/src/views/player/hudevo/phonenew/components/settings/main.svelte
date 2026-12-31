<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { fade } from 'svelte/transition'
    import { charSim, charName } from 'store/chars';
    import { executeClientAsyncToGroup, executeClientToGroup } from "api/rage";
    import { phoneDisplayPrefs } from '../../stores';
    export let onSelectedView;

    function updateBrightness(event) {
        const brightness=Number(event.currentTarget.value);
        if(!Number.isSafeInteger(brightness)||brightness<30||brightness>100||!$phoneDisplayPrefs.ready)return;
        phoneDisplayPrefs.update(v=>({...v,brightness}));
    }
    function commitDisplay(){
        if($phoneDisplayPrefs.ready)executeClientToGroup("settings.display",$phoneDisplayPrefs.brightness,$phoneDisplayPrefs.doNotDisturb);
    }
    function updateDnd(event){
        if(!$phoneDisplayPrefs.ready)return;
        phoneDisplayPrefs.update(v=>({...v,doNotDisturb:event.currentTarget.checked}));
        commitDisplay();
    }

    // Native checkbox keyboard activation remains intact; stop the game bridge
    // receiving the same Space release as a shortcut.
    const stopSwitchKey = (event) => {
        if (event.key === " " || event.key === "Spacebar") event.stopPropagation();
    };

    let isAir = false;
    executeClientAsyncToGroup("settings.isAir").then((result) => {
        isAir = result;
    });

    const updateAirStatus = (event) => {
        if (!window.loaderData.delay ("phone.updateAirStatus", 1 * 60)) {
            event.currentTarget.checked = isAir;
            return;
        }

        isAir = event.currentTarget.checked;
        executeClientToGroup("settings.air")
    }

    const onRemoveSim = () => {
        if (!window.loaderData.delay ("phone.onRemoveSim", 5))
            return;

        executeClientToGroup("settings.removeSim")
    }

    let forbesVisible = false;
    executeClientAsyncToGroup("settings.forbesVisible").then((result) => {
        forbesVisible = result;
    });

    const updateForbesVisible = (event) => {
        if (!window.loaderData.delay ("phone.updateAirStatus", 1 * 60)) {
            event.currentTarget.checked = forbesVisible;
            return;
        }

        forbesVisible = event.currentTarget.checked;
        executeClientToGroup("settings.forbesVisible")
    }

</script>
<div class="newphone__settings_content" in:fade>
    <div class="box-center box-between w-1 newphone__project_padding16">
        <div class="newphone__maps_header">{translateText('player2', 'Настройки')}</div>
        <div></div>
    </div>
    <div class="newphone__contacts_info newphone__project_padding16 b-white">
        <div class="newphone__contacts_avatar phoneicons-contacts" aria-hidden="true"></div>
        <div class="box-column">
            <div>{$charName || 'Мой профиль'}</div>
            <div class="gray">Мой номер: {$charSim == -1 ? "Нет сим-карты" : $charSim}</div>
        </div>
    </div>
    <div class="newphone__contacts_list n-p big">
        <div class="newphone__settings_element">
            <div class="newphone__settings_icon mute">
                <div class="phoneicons-black-plane"></div>
            </div>
            <div class="box-between w-1">
                <div>{translateText('player2', 'Авиарежим')}</div>
                <div class="sound__input-block switch-box">
                    <label class="switch">
                        <input type="checkbox" role="switch" class="native-phone-switch" aria-label="Авиарежим" checked={isAir} onchange={updateAirStatus} onkeydown={stopSwitchKey} onkeyup={stopSwitchKey}>
                        <span class="slider round"></span>
                    </label>
                </div>
            </div>
        </div>
        <div class="newphone__settings_element">
            <div class="newphone__settings_icon regal-dnd-icon" aria-hidden="true">☾</div>
            <div class="box-between w-1"><div>Не беспокоить</div>
                <div class="sound__input-block switch-box"><label class="switch">
                    <input type="checkbox" role="switch" class="native-phone-switch" aria-label="Не беспокоить" checked={$phoneDisplayPrefs.doNotDisturb} onchange={updateDnd} disabled={!$phoneDisplayPrefs.ready} onkeydown={stopSwitchKey} onkeyup={stopSwitchKey}>
                    <span class="slider round"></span>
                </label></div>
            </div>
        </div>
        <div class="newphone__settings_element">
            <div class="newphone__settings_icon regal-brightness-icon" aria-hidden="true">☀</div>
            <div class="box-between w-1"><div>Яркость</div>
                <input class="regal-brightness-slider" type="range" min="30" max="100" step="1" value={$phoneDisplayPrefs.brightness} aria-label="Яркость" disabled={!$phoneDisplayPrefs.ready} oninput={updateBrightness} onchange={commitDisplay}>
            </div>
        </div>
        <div class="regal-settings-spacer"></div>
        <div class="newphone__settings_element" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectedView("Wallpaper")}>
            <div class="newphone__settings_icon wallpaper"></div>
            <div class="box-between w-1">
                <div>{translateText('player2', 'Обои')}</div>
                <div class="phoneicons-Button newphone__chevron-back"></div>
            </div>
        </div>
        <div class="newphone__settings_element" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectedView("SoundList")}>
            <div class="newphone__settings_icon sound"></div>
            <div class="box-between w-1">
                <div>{translateText('player2', 'Рингтоны')}</div>
                <div class="phoneicons-Button newphone__chevron-back"></div>
            </div>
        </div>
        <div class="newphone__settings_element" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectedView("SmsList")}>
            <div class="newphone__settings_icon sounds"></div>
            <div class="box-between w-1 last-child">
                <div>{translateText('player2', 'Уведомления')}</div>
                <div class="phoneicons-Button newphone__chevron-back"></div>
            </div>
        </div>
        <div class="regal-settings-spacer"></div>
        <div class="newphone__settings_element">
            <div class="newphone__settings_icon forbes">
                <div class="forbes"></div>
            </div>
            <div class="box-between w-1">
                <div>{translateText('player2', 'Приватность в Forbes')}</div>
                <div class="sound__input-block switch-box">
                    <label class="switch">
                        <input type="checkbox" role="switch" class="native-phone-switch" aria-label="Приватность в Forbes" checked={forbesVisible} onchange={updateForbesVisible} onkeydown={stopSwitchKey} onkeyup={stopSwitchKey}>
                        <span class="slider round"></span>
                    </label>
                </div>
            </div>
        </div>
        <div class="regal-settings-spacer"></div>
        {#if $charSim !== -1}
        <div class="newphone__settings_element bot" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onRemoveSim}>
            <div class="red">
                {translateText('player2', 'Извлечь SIM карту')}
            </div>
        </div>
        {/if}
    </div>
</div>