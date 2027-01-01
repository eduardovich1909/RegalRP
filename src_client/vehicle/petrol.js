// Display-only snapshot from the same server-issued station quote. The server
// still validates/settles all purchases. A delayed CEF callback cannot spend
// or close a newer quote.
let currentQuote = null;
let currentDisplay = null;
const validQuote = token => typeof token === 'string' && /^[a-f0-9]{32}$/i.test(token);
const int = (n,min,max) => Number.isSafeInteger(n)&&n>=min&&n<=max;
const maxInt=2147483647;
const safeText=(v,n)=>typeof v==='string'?v.trim().replace(/[\x00-\x1f\x7f]/g,'').slice(0,n):'';
const parseDisplay=raw=>{
    let v;
    try{if(typeof raw!=='string'||raw.length>4096)return null;v=JSON.parse(raw);}catch{return null;}
    if(!v||!int(v.bizId,0,maxInt)||!int(v.maxFuel,1,500)||!int(v.fuel,0,v.maxFuel-1)||
        !int(v.unitPrice,1,maxInt)||!int(v.stock,1,maxInt)||!int(v.cash,0,Number.MAX_SAFE_INTEGER)||
        !int(v.governmentLiters,0,Math.min(v.stock,v.maxFuel-v.fuel))||![v.x,v.y,v.z].every(Number.isFinite))return null;
    let address=safeText(v.address,120);
    if(!address&&typeof global.getStreetName==='function')try{address=safeText(global.getStreetName(v.x,v.y,v.z),120);}catch{}
    if(!address||address==='NULL')address='';
    let model=safeText(v.model,64).toLowerCase();
    let displayName='';
    // Native/faction vehicles may have only a numeric model hash in the offer.
    // The local native label is display-only; use artwork key only if hash agrees.
    if(int(v.hash,0,4294967295)&&mp.game?.vehicle&&mp.game?.ui)try{
        const label=mp.game.vehicle.getDisplayNameFromVehicleModel(v.hash);
        const title=mp.game.ui.getLabelText(label);
        if(typeof title==='string'&&title!=='NULL')displayName=safeText(title,100);
        if(/^\d+$/.test(model)&&typeof label==='string'&&/^[a-z0-9_]{1,64}$/i.test(label)&&
            typeof mp.game.joaat==='function'&&(mp.game.joaat(label)>>>0)===(v.hash>>>0))model=label.toLowerCase();
    }catch{}
    if(!/^[a-z0-9_]{1,64}$/.test(model)||/^\d+$/.test(model))model='';
    const free=v.maxFuel-v.fuel;
    const maxBuy=Math.min(free,v.stock,Math.floor(v.cash/v.unitPrice),Math.floor(maxInt/v.unitPrice));
    return {bizId:v.bizId,x:v.x,y:v.y,z:v.z,address,model,displayName,fuel:v.fuel,maxFuel:v.maxFuel,
        unitPrice:v.unitPrice,stock:v.stock,cash:v.cash,governmentLiters:v.governmentLiters,maxBuy,free};
};
gm.events.add('openPetrol', (token, raw) => {
    try {
        if (!validQuote(token) || global.menuCheck()) return;
        const display=parseDisplay(raw);
        if (!display) return;
        currentQuote = token;currentDisplay=display;
        global.menuOpen();
        mp.gui.emmit(`window.stationFuelQuote=${JSON.stringify(token)}; window.stationFuelDisplay=${JSON.stringify(display)}; window.router.setView("PlayerGasStation");`);
        gm.discord(translateText("Заправляется"));
    } catch (e) {
        mp.events.callRemote("client_trycatch","vehicle/petrol","openPetrol",e.toString());
    }
});
const close = () => {
    currentQuote = null;currentDisplay=null;
    global.menuClose();
    mp.gui.emmit(`window.stationFuelQuote=null; window.stationFuelDisplay=null; window.router.setHud();`);
};
const buy = (quote, quantity) => {
    if (!validQuote(quote) || quote !== currentQuote || !currentDisplay || !Number.isInteger(quantity) || quantity <= 0) return;
    if(quantity===9999){if(currentDisplay.maxBuy!==currentDisplay.free)return;}
    else if(quantity===99999){if(currentDisplay.governmentLiters<1)return;}
    else if(quantity>currentDisplay.maxBuy)return;
    currentQuote = null;
    mp.events.callRemote('petrol.buy', quote, quantity);
    close();
};
gm.events.add('petrol', (quote, quantity) => buy(quote, quantity));
gm.events.add('petrol.full', quote => buy(quote,9999));
gm.events.add('petrol.gov', quote => buy(quote,99999));
gm.events.add('closePetrol', quote => {
    if (!validQuote(quote) || quote !== currentQuote) return;
    mp.events.callRemote("petrol.cancel",quote);
    close();
});
