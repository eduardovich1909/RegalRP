const {snapshot,legacy,current}=require('../../shared/weather-forecast.cjs');
const clientName="client.phone.",rpcName="rpc.phone.";
phoneData.weatherList=[];
let forecast=null;
const publish=()=>{
    if(mp.gui&&typeof mp.gui.emmit==="function"){
        mp.gui.emmit("window.listernEvent('phoneWeatherForecast')");
        mp.gui.emmit("window.listernEvent('phoneWeatherWidget')");
        mp.gui.emmit("window.listernEvent('phoneWeatherLock')");
    }
};

gm.events.add(clientName+"initWeather",json=>{
    const rows=legacy(json);
    if(rows!==null&&!forecast){phoneData.weatherList=rows;publish();}
});
gm.events.add(clientName+"weatherSnapshot",json=>{
    const value=snapshot(json);
    if(!value||(forecast&&value.revision<forecast.revision))return;
    forecast=value;
    // Keep old consumers compatible, but derive them from this same authoritative projection.
    phoneData.weatherList=[value.current,...value.slots];
    publish();
});
rpc.register(rpcName+"getWeatherForecast",()=>JSON.stringify(forecast));
rpc.register(rpcName+"getWeather",()=>JSON.stringify(phoneData.weatherList.slice(0,6)));
rpc.register(rpcName+"getCurrentWeather",()=>JSON.stringify(forecast?forecast.current:phoneData.weatherList[0]||null));

// Compatibility with an older server. Once an authoritative revision has arrived,
// an undated legacy packet cannot mutate the week or overwrite the effective condition.
gm.events.add(clientName+"addWeather",(weatherId,hour,minute,temp)=>{
    if(forecast)return;
    const row=current({weatherId,hour,minute,temp});
    if(!row||row.minute===null||row.temp===null)return;
    if(phoneData.weatherList.length)phoneData.weatherList.shift();
    phoneData.weatherList.push(row);
    publish();
});
gm.events.add(clientName+"updWeather",(weatherId,temp)=>{
    if(forecast||!phoneData.weatherList.length)return;
    const row=current({...phoneData.weatherList[0],weatherId,temp});
    if(!row)return;
    phoneData.weatherList[0]=row;
    publish();
});
