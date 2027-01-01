import { writable } from 'svelte/store';

window.hudStore = {};

export const isPlayer = writable(true);
window.hudStore.isPlayer = (value) => isPlayer.set (value);

export const isHelp = writable(true);
window.hudStore.isHelp = (value) => isHelp.set (value);

export const isWaterMark = writable(true);
window.hudStore.isWaterMark = (value) => isWaterMark.set (value);

export const isInputToggled = writable(false);
window.hudStore.isInputToggled = (value) => {
    isInputToggled.set (value);
    
    if (mp)
        mp.invoke('setTypingInChatState', value);
}

export const isPhone = writable(false);
window.hudStore.isPhone = (value) => isPhone.set (value);

export const inVehicle = writable(false);
window.hudStore.inVehicle = (value) => inVehicle.set (value);
// Only the weather currently applied by the RAGE client; no invented temperature.
const worldWeatherNames={EXTRASUNNY:'Ясно',CLEAR:'Ясно',CLOUDS:'Облачно',SMOG:'Смог',FOGGY:'Туман',OVERCAST:'Пасмурно',RAIN:'Дождь',THUNDER:'Гроза',CLEARING:'Проясняется',NEUTRAL:'Облачно',SNOW:'Снег',BLIZZARD:'Метель',SNOWLIGHT:'Небольшой снег',XMAS:'Снег',HALLOWEEN:'Пасмурно'};
export const worldWeather=writable(null);
export const worldWeatherCode=writable(null);
window.hudStore.worldWeather=value=>{
    const code=typeof value==='string'&&Object.prototype.hasOwnProperty.call(worldWeatherNames,value)?value:null;
    worldWeatherCode.set(code);
    worldWeather.set(code===null?null:worldWeatherNames[code]);
};
