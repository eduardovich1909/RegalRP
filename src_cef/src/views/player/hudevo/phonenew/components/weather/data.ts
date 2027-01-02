export const weatherName=Object.freeze({
    cloud:'Облачно',fog:'Туман',rain:'Дождь',snow:'Снег',sunny:'Солнечно',thunder:'Гроза',
    night:'Ясно',nightcloud:'Облачно',nightfog:'Туман',nightrain:'Дождь',nightthunder:'Гроза',
    nightsnow:'Снег',halloween:'Хэллоуин',unknown:'Нет данных'
});
export type WeatherKind = keyof typeof weatherName;
export const formatTime=(value: unknown): string=>typeof value==='number'&&Number.isSafeInteger(value)&&value>=0&&value<=59?String(value).padStart(2,'0'):'—';
const kinds=['sunny','sunny','cloud','cloud','fog','cloud','rain','thunder','rain','cloud','snow','snow','snow','snow','halloween'] as const;
export function getWeatherIdToName(weatherId: unknown,hour: unknown): WeatherKind{
    if(typeof weatherId!=='number'||!Number.isInteger(weatherId)||weatherId<0||weatherId>14)return 'unknown';
    const day=typeof hour==='number'&&Number.isInteger(hour)&&hour>7&&hour<21;
    const kind=kinds[weatherId];
    return kind==='halloween'||day?kind:kind==='sunny'?'night':`night${kind}`;
}
export const weekdayNames=['Вс','Пн','Вт','Ср','Чт','Пт','Сб'];
