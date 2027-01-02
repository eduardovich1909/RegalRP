'use strict';
const {createHandlingProbe}=require('./handlingProbe.ts');
const {analyzeHandlingRun}=require('./handlingMeasurement.ts');
const {captureHandlingBaseline}=require('./handlingBaseline.ts');
let active=null,timer=null;
const chat=text=>{const message='[Handling] '+text;mp.gui.chat.push(message);if(mp.console&&typeof mp.console.logInfo==='function')mp.console.logInfo(message);};
const now=()=>mp.game.gameplay.getGameTimer();
const player=()=>mp.players.local;
function ownDriver(v){try{return !!v&&mp.vehicles.exists(v)&&player().vehicle===v&&v.handle>0&&v.getPedInSeat(-1)===player().handle;}catch{return false;}}
function clear(){if(timer!==null){clearInterval(timer);timer=null;}active=null;}
function cancel(){if(active){active.probe.cancel();clear();chat('Замер отменён.');}}
function report(r,model,mode){
    if(r.status==='invalid'){chat('Замер недействителен: '+(r.reason||'неполные данные')+'. Повтори на ровной дороге.');return;}
    if(r.status!=='complete'||!r.measurement)return;
    const m=r.measurement,parts=[];
    if(mp.console&&typeof mp.console.logInfo==='function')mp.console.logInfo('[Handling measurement] '+JSON.stringify({schema:1,modelHash:model>>>0,mode,measurement:m}));
    if(m.zeroTo100Seconds!==null)parts.push('0–100: '+m.zeroTo100Seconds.toFixed(2)+' с');
    if(m.maxObservedKmh!==null)parts.push('наблюдаемый максимум: '+m.maxObservedKmh.toFixed(1)+' км/ч');
    if(m.observedPlateauKmh!==null)parts.push('плато 5 с: '+m.observedPlateauKmh.toFixed(1)+' км/ч');
    if(m.brakeToStopSeconds!==null&&m.brakeDistanceMetres!==null)parts.push('100–почти 0: '+m.brakeToStopSeconds.toFixed(2)+' с, '+m.brakeDistanceMetres.toFixed(1)+' м');
    chat('Модель '+(model>>>0)+': '+(parts.length?parts.join(' | '):'недостаточно данных')+'. Это наблюдение в игре, не паспортное значение.');
}
function tick(){
    const s=active;if(!s)return;
    try{
        const v=s.vehicle;if(!ownDriver(v)||v.handle!==s.handle||v.remoteId!==s.remoteId||v.model!==s.model){cancel();return;}
        const r=s.probe.observe({tMs:now(),speedMps:v.getSpeed(),vehicle:s.handle,driver:true,onGround:v.isOnAllWheels(),collision:v.hasCollidedWithAnything(),throttle:mp.game.controls.getControlNormal(0,71),brake:mp.game.controls.getControlNormal(0,72)});
        if(r.status!=='waiting'&&r.status!=='running'){clear();report(r,s.model,s.mode);}
    }catch{clear();chat('Нативные данные недоступны; замер отменён.');}
}
// Server command authorizes an admin to start the local, read-only capture.
// Local event invocation cannot modify physics or send a server-side operation.
mp.events.add('client.regal.handling.probe',mode=>{
    if(mode==='stop'){cancel();return;}
    if(mode!=='acceleration'&&mode!=='braking'&&mode!=='snapshot')return;
    const v=player().vehicle;if(!ownDriver(v)){chat('Нужно быть за рулём.');return;}
    if(mode==='snapshot'){
        try{
            const speed=v.getSpeed();
            if(!Number.isFinite(speed)||speed<0||speed>.5){chat('Остановись перед считыванием параметров.');return;}
            if(!mp.console||typeof mp.console.logInfo!=='function'){chat('Консоль недоступна.');return;}
            const snapshot=captureHandlingBaseline(v);
            if(!snapshot||!ownDriver(v)){chat('Нативные параметры недоступны.');return;}
            mp.console.logInfo('[Handling baseline] '+JSON.stringify(snapshot));
            const available=Object.values(snapshot.fields).filter(p=>p.current!==null||p.default!==null).length;
            chat('Модель '+snapshot.modelHash+': '+available+' полей в консоли. Это исходные нативные данные, не измерения.');
        }catch{chat('Не удалось считать параметры.');}
        return;
    }
    cancel();
    try{active={vehicle:v,handle:v.handle,remoteId:v.remoteId,model:v.model,mode,probe:createHandlingProbe(mode,v.handle,now(),analyzeHandlingRun)};timer=setInterval(tick,50);chat(mode==='acceleration'?'Остановись на ровной дороге, затем удерживай газ. Отпусти газ для результата.':'На ровной дороге достигни 100–102 км/ч и полностью нажми тормоз.');}
    catch{clear();chat('Не удалось начать замер.');}
});
mp.events.add('playerLeaveVehicle',cancel);
mp.events.add('entityStreamOut',entity=>{if(active&&entity===active.vehicle)cancel();});
