export const weatherName=Object.freeze({
    cloud:'Облачно',fog:'Туман',rain:'Дождь',snow:'Снег',sunny:'Солнечно',thunder:'Гроза',
    night:'Ясно',nightcloud:'Облачно',nightfog:'Туман',nightrain:'Дождь',nightthunder:'Гроза',
    nightsnow:'Снег',halloween:'Хэллоуин',unknown:'Нет данных'
});
export const formatTime=value=>Number.isSafeInteger(value)&&value>=0&&value<=59?String(value).padStart(2,'0'):'—';
export function getWeatherIdToName(weatherId,hour){
    if(!Number.isInteger(weatherId)||weatherId<0||weatherId>14)return 'unknown';
    const day=Number.isInteger(hour)&&hour>7&&hour<21;
    const kinds=['sunny','sunny','cloud','cloud','fog','cloud','rain','thunder','rain','cloud','snow','snow','snow','snow','halloween'];
    const kind=kinds[weatherId];
    return kind==='halloween'||day?kind:kind==='sunny'?'night':'night'+kind;
}
export const weekdayNames=['Вс','Пн','Вт','Ср','Чт','Пт','Сб'];
