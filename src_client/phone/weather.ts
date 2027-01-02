import type { WeatherCurrent, WeatherSnapshot } from '../../shared/weather-forecast.cjs';

// Only the weather-specific native event and RPC boundary is declared here.
// Wire values are unknown until the shared runtime validator accepts them.
type WeatherEvents = {
    'client.phone.initWeather': [json: unknown];
    'client.phone.weatherSnapshot': [json: unknown];
    'client.phone.addWeather': [weatherId: unknown, hour: unknown, minute: unknown, temp: unknown];
    'client.phone.updWeather': [weatherId: unknown, temp: unknown];
};
type WeatherRpc = 'rpc.phone.getWeatherForecast' | 'rpc.phone.getWeather' | 'rpc.phone.getCurrentWeather';
declare const require: (path: '../../shared/weather-forecast.cjs') => typeof import('../../shared/weather-forecast.cjs');
declare const phoneData: {weatherList: WeatherCurrent[]};
declare const gm: {events: {add<K extends keyof WeatherEvents>(name: K, handler: (...args: WeatherEvents[K]) => void): void}};
declare const rpc: {register(name: WeatherRpc, handler: () => string): void};
declare const mp: {gui?: {emmit?: (command: string) => void}};

const {snapshot,legacy,current}=require('../../shared/weather-forecast.cjs');
phoneData.weatherList=[];
let forecast: WeatherSnapshot | null=null;
const publish=()=>{
    if(mp.gui&&typeof mp.gui.emmit==="function"){
        mp.gui.emmit("window.listernEvent('phoneWeatherForecast')");
        mp.gui.emmit("window.listernEvent('phoneWeatherWidget')");
        mp.gui.emmit("window.listernEvent('phoneWeatherLock')");
    }
};

gm.events.add("client.phone.initWeather",json=>{
    const rows=legacy(json);
    if(rows!==null&&!forecast){phoneData.weatherList=rows;publish();}
});
gm.events.add("client.phone.weatherSnapshot",json=>{
    const value=snapshot(json);
    if(!value||(forecast&&value.revision<forecast.revision))return;
    forecast=value;
    // Keep old consumers compatible, but derive them from this same authoritative projection.
    phoneData.weatherList=[value.current,...value.slots];
    publish();
});
rpc.register("rpc.phone.getWeatherForecast",()=>JSON.stringify(forecast));
rpc.register("rpc.phone.getWeather",()=>JSON.stringify(phoneData.weatherList.slice(0,6)));
rpc.register("rpc.phone.getCurrentWeather",()=>JSON.stringify(forecast?forecast.current:phoneData.weatherList[0]||null));

// Compatibility with an older server. Once an authoritative revision has arrived,
// an undated legacy packet cannot mutate the week or overwrite the effective condition.
gm.events.add("client.phone.addWeather",(weatherId,hour,minute,temp)=>{
    if(forecast)return;
    const row=current({weatherId,hour,minute,temp});
    if(!row||row.minute===null||row.temp===null)return;
    if(phoneData.weatherList.length)phoneData.weatherList.shift();
    phoneData.weatherList.push(row);
    publish();
});
gm.events.add("client.phone.updWeather",(weatherId,temp)=>{
    if(forecast||!phoneData.weatherList.length)return;
    const row=current({...phoneData.weatherList[0],weatherId,temp});
    if(!row)return;
    phoneData.weatherList[0]=row;
    publish();
});
