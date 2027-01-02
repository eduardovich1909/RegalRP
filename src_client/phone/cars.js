const
    clientName = "client.phone.cars.",
    rpcName = "rpc.phone.cars.",
    serverName = "server.phone.cars.";

let vehiclesList = [];
let inGarage = false;
let isOwner = false;
let filterData = [];
let state = "loading";
let capacity = null;
let scope = null;
let requestCounter = 0;
let pendingRequest = null;
let retryTimer = null;
let retryCount = 0;
const cancelRetry = () => {
    if (retryTimer !== null) clearTimeout(retryTimer);
    retryTimer = null;
};
const categories = new Set(["personal", "rent", "homeowner", "resident", "key"]);
const statuses = new Set(["road", "occupied", "stored", "garage", "assigned", "impound", "air-service", "pending", "unavailable"]);
const categoryLabel = (category) => translateText({personal:"Личный",rent:"Аренда",homeowner:"Домовладельца",resident:"Подселённого",family:"Семейный",key:"Доступ по ключу"}[category]);

// House parking also consumes vehicle rows, but never shares the
// Auto Plus request/cache. Garage slot changes must not clobber the phone.
let houseCars = [];
function parseRows(rows,isOwner,phoneCatalog=false) {
    if (!Array.isArray(rows)) throw new Error("Invalid vehicle list");
    const cars=[];
    const ids = new Set();
    for (const item of rows) {
        if (!Array.isArray(item) || typeof item[1] !== "string" || !item[1].trim() || typeof item[2] !== "string" || !item[2].trim()) continue;
        const family = item[0] === "family";
        if (family) {
            if (!phoneCatalog || !Number.isSafeInteger(item[3]) || item[3] <= 0 || item[4]?.category !== "family") continue;
            const key = `family:${item[3]}:${item[2]}`;
            if(ids.has(key))continue;
            ids.add(key);
            const status=statuses.has(item[4]?.status)?item[4].status:"unavailable";
            cars.push({model:item[1],number:item[2],organizationId:item[3],category:"family",header:categoryLabel("family"),status,
                canLocate:item[4]?.canLocate===true&&["road","occupied"].includes(status),canDeliver:false});
            continue;
        }
        const rent = item[0] === "rent";
        if (!rent && (!Number.isSafeInteger(item[0]) || item[0] <= 0)) continue;
        const id = rent ? `rent:${item[2]}` : item[0];
        if (ids.has(id)) continue;
        ids.add(id);
        const meta = rent ? item[6] : item[10];
        const fallback = rent ? "rent" : typeof item[9] === "number" ? "personal" : isOwner ? "resident" : "homeowner";
        if(!phoneCatalog&&meta?.category==="key")continue;
        const category = !rent && categories.has(meta?.category) && meta.category !== "rent" ? meta.category : fallback;
        const status = statuses.has(meta?.status) ? meta.status : rent ? "unavailable" : item[5] ? "impound" : item[3] ? "garage" : item[7] ? "road" : "unavailable";
        const canLocate = typeof meta?.canLocate === "boolean" ? meta.canLocate : category==="key"?false:rent || !item[3] && !!item[7];
        const canDeliver=category==="personal"&&(!rent)&&["stored","road","occupied"].includes(status)&&meta?.canDeliver!==false;
        const common = {model:item[1],number:item[2],category,status,canLocate,canDeliver,header:categoryLabel(category)};
        if (rent) {
            cars.push({...common,isRent:true,date:item[3],rentPrice:item[4],isJob:item[5]});
        } else {
            cars.push({...common,sqlId:item[0],isCarGarage:item[3],place:item[4],ticket:item[5],isAir:item[6],isCreate:item[7],color:item[8],sell:category==="personal"?item[9]:null});
        }
    }
    return cars;
}
gm.events.add(clientName+"houseInit",(raw,_inGarage,owner)=>{
    try { houseCars=parseRows(JSON.parse(raw),!!owner).filter(car=>!car.isRent); }
    catch { houseCars=[]; }
    mp.gui.emmit("window.listernEvent('phoneHouseCarsLoad')");
});
gm.events.add(clientName+"houseError",()=>{
    houseCars=[];
    mp.gui.emmit("window.listernEvent('phoneHouseCarsLoad')");
});
rpc.register(rpcName+"houseCarsList",()=>JSON.stringify(houseCars));

const actor = () => Number.isSafeInteger(global.regalUiActor) && global.regalUiActor>0 ? global.regalUiActor : null;
const eligible = () => global.loggedin===true && actor()!==null;
const visible = () => eligible() && global.isPhoneOpen===true;
const maxAge = 15000;
let receivedAt=0, revision=0, timeout=null, pendingActor=null, pendingAction=null, selectedKey='';
const fresh = () => eligible() && state==="ready" && scope===actor() && Date.now()-receivedAt<maxAge;
const keyOf = car => car.category==="family" ? `family:${car.organizationId}:${car.number}` : car.isRent ? `rent:${car.number}:${car.date ?? ''}` : `car:${car.sqlId}`;
const reset = (nextState) => {
    vehiclesList = []; filterData = []; inGarage = false; isOwner = false; capacity = null;
    scope = null; state = nextState; receivedAt=0; revision=0;
};
const publish = () => mp.gui.emmit(`window.regalAutoPlusSnapshot = ${JSON.stringify(snapshot())}; window.listernEvent('phoneCarsLoad');`);
function clearPending(){
    cancelRetry(); if(timeout!==null)clearTimeout(timeout);timeout=null;
    pendingRequest=null;pendingActor=null;pendingAction=null;
}
function resetScope(){clearPending();selectedKey='';houseCars=[];reset("error");publish();mp.gui.emmit("window.listernEvent('phoneHouseCarsLoad')");}
function fail(request){if(pendingRequest!==request)return;clearPending();selectedKey='';reset("error");publish();}
function request(force=false) {
    if(!eligible())return;
    const id=actor();
    if(pendingRequest!==null&&pendingActor===id){publish();return;}
    if(!force&&fresh()){publish();return;}
    clearPending();
    if(!fresh())reset("loading");
    if(requestCounter>=2147483647){reset("error");publish();return;}
    pendingRequest=++requestCounter;pendingActor=id;retryCount=0;
    const request=pendingRequest;
    timeout=setTimeout(()=>fail(request),8000);
    try{mp.events.callRemote(serverName+"load",request,id);}catch{fail(request);}
    publish();
}
gm.events.add("client.regal.ui.prewarm",id=>{if(id===actor())request();});
gm.events.add("client.regal.profile.scope",id=>{if(id!==actor())resetScope();});
for(const event of ["client.character.selection.accepted","toslots","client:OnSelectCharacterv2","client:OnCreateCharacterv2"])gm.events.add(event,resetScope);
gm.events.add(clientName+"open",()=>{selectedKey='';request();});
gm.events.add(clientName+"close",()=>{selectedKey='';pendingAction=null;publish();});
gm.events.add(clientName+"load",()=>{if(visible())request();});
gm.events.add(clientName+"detail",key=>{
    if(!visible())return;
    if(!fresh()){request(true);return;}
    if(!vehiclesList.some(car=>keyOf(car)===key))return;
    selectedKey=key;pendingAction=null;request(true);
});
gm.events.add(clientName+"back",()=>{selectedKey='';pendingAction=null;});
gm.events.add(clientName+"refresh",()=>{if(visible()){selectedKey='';pendingAction=null;request(true);}});

function allowed(car,action,nearGarage){
    if(!car)return false;
    if(action==="gps")return car.canLocate===true;
    if(car.category==="rent")return action==="stoprent"||action==="datetime"&&!car.isJob;
    if(car.category!=="personal"||car.status==="pending")return false;
    if(action==="deliver")return car.canDeliver===true;
    if(car.ticket)return false;
    if(action==="sell")return typeof car.sell==="number"&&car.sell>0;
    if(!car.isCreate)return false;
    if(action==="key")return true;
    if(action==="changekey"&&!(typeof car.sell==="number"&&car.sell>0))return false;
    if(action==="repair"&&car.status==="occupied"||action==="evac"&&car.status!=="road")return false;
    if(!["repair","changekey","evac"].includes(action))return false;
    return car.isAir||nearGarage&&car.place!==-1&&(action!=="evac"||!car.isCarGarage);
}
function performAction(intent){
    if(!intent||!visible()||!fresh()||selectedKey!==intent.key||scope!==intent.actor||revision!==intent.request)return;
    const car=vehiclesList.find(c=>keyOf(c)===intent.key);
    // A changed row (including price, category, native status, rent expiration,
    // access and plate) only updates the UI: never silently reuse its old action.
    if(!car||JSON.stringify(car)!==intent.row||inGarage!==intent.inGarage||!allowed(car,intent.action,inGarage))return;
    if(car.category==="family"){
        if(intent.action!=="gps")return;
        mp.events.callRemote(serverName+"familyGps",car.organizationId,car.number);
    }else if(car.isRent)mp.events.call("client.rentcar.func",intent.action==="gps"?"gpstrack":intent.action);
    else mp.events.call("client.vehicle.action",car.number,intent.action);
    if(car.isRent||["gps","deliver","sell"].includes(intent.action))mp.events.call("client.phone.close");
}
gm.events.add(clientName+"action",(key,action,version)=>{
    if(!visible()||pendingRequest!==null||selectedKey!==key||revision!==version)return;
    if(!fresh()){request(true);return;}
    const car=vehiclesList.find(c=>keyOf(c)===key);
    if(!allowed(car,action,inGarage))return;
    request(true);
    if(pendingRequest!==null&&pendingActor===actor())pendingAction={key,action,actor:actor(),request:pendingRequest,row:JSON.stringify(car),inGarage};
});

gm.events.add(clientName+"init",(vehiclesJson,_inGarage,_isOwner,infoJson,request)=>{
    if(pendingRequest!==request||pendingActor!==actor()||!eligible())return;
    const intent=pendingAction;
    try{
        const info=JSON.parse(infoJson);
        if(info?.scope!==pendingActor)throw Error("Wrong actor");
        const rows=parseRows(JSON.parse(vehiclesJson),!!_isOwner,true);
        clearPending(); reset("loading");
        inGarage=!!_inGarage;isOwner=!!_isOwner;vehiclesList=rows;
        filterData=[...new Set(rows.map(car=>car.header))];
        scope=info.scope;
        if(Number.isSafeInteger(info.garageCapacity)&&Number.isSafeInteger(info.garageOccupied)&&info.garageCapacity>=0&&info.garageOccupied>=0&&info.garageOccupied<=info.garageCapacity)
            capacity={garageCapacity:info.garageCapacity,garageOccupied:info.garageOccupied};
        state="ready";receivedAt=Date.now();revision=request;
    }catch{clearPending();reset("error");selectedKey='';}
    publish();
    performAction(intent);
});
gm.events.add(clientName+"retry",(request,delay)=>{
    if(pendingRequest!==request||pendingActor!==actor()||retryTimer!==null)return;
    if(!Number.isInteger(delay)||delay<1||delay>500||retryCount>=2){fail(request);return;}
    retryCount++;
    retryTimer=setTimeout(()=>{
        retryTimer=null;
        if(pendingRequest===request&&pendingActor===actor()&&eligible()){
            try{mp.events.callRemote(serverName+"load",request,pendingActor);}catch{fail(request);}
        }else fail(request);
    },delay+25);
});
gm.events.add(clientName+"error",fail);

const snapshot=()=>{
    if(!visible())return {state:"error",cars:[],scope:null,capacity:null,inGarage:false,refreshing:false,revision:0};
    if(!fresh())return {state:state==="error"?"error":"loading",cars:[],scope:null,capacity:null,inGarage:false,refreshing:pendingRequest!==null,revision:0};
    return {state,cars:vehiclesList,capacity,scope,inGarage,refreshing:pendingRequest!==null,revision,expiresAt:receivedAt+maxAge};
};
rpc.register(rpcName+"filterData",()=>JSON.stringify(visible()&&fresh()?filterData:[]));
rpc.register(rpcName+"getCarsList",()=>JSON.stringify(snapshot().cars));
rpc.register(rpcName+"catalogData",()=>JSON.stringify(snapshot()));
rpc.register(rpcName+"inGarage",()=>visible()&&fresh()&&inGarage);
rpc.register(rpcName+"isOwner",()=>visible()&&fresh()&&isOwner);
