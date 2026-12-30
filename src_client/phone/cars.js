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
const categories = new Set(["personal", "rent", "homeowner", "resident"]);
const statuses = new Set(["road", "occupied", "stored", "garage", "assigned", "impound", "air-service", "pending", "unavailable"]);
const categoryLabel = (category) => translateText({personal:"Личный",rent:"Аренда",homeowner:"Домовладельца",resident:"Подселённого"}[category]);

// House parking also consumes vehicle rows, but never shares the
// Auto Plus request/cache. Garage slot changes must not clobber the phone.
let houseCars = [];
function parseRows(rows,isOwner) {
    if (!Array.isArray(rows)) throw new Error("Invalid vehicle list");
    const cars=[];
    const ids = new Set();
    for (const item of rows) {
        if (!Array.isArray(item) || typeof item[1] !== "string" || !item[1].trim() || typeof item[2] !== "string" || !item[2].trim()) continue;
        const rent = item[0] === "rent";
        if (!rent && (!Number.isSafeInteger(item[0]) || item[0] <= 0)) continue;
        const id = rent ? `rent:${item[2]}` : item[0];
        if (ids.has(id)) continue;
        ids.add(id);
        const meta = rent ? item[6] : item[10];
        const fallback = rent ? "rent" : typeof item[9] === "number" ? "personal" : isOwner ? "resident" : "homeowner";
        const category = !rent && categories.has(meta?.category) && meta.category !== "rent" ? meta.category : fallback;
        const status = statuses.has(meta?.status) ? meta.status : rent ? "unavailable" : item[5] ? "impound" : item[3] ? "garage" : item[7] ? "road" : "unavailable";
        const canLocate = typeof meta?.canLocate === "boolean" ? meta.canLocate : rent || !item[3] && !!item[7];
        const common = {model:item[1],number:item[2],category,status,canLocate,header:categoryLabel(category)};
        if (rent) {
            cars.push({...common,isRent:true,date:item[3],rentPrice:item[4],isJob:item[5]});
        } else {
            cars.push({...common,sqlId:item[0],isCarGarage:item[3],place:item[4],ticket:item[5],isAir:item[6],isCreate:item[7],color:item[8],sell:item[9]});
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

const reset = (nextState) => {
    vehiclesList = [];
    filterData = [];
    inGarage = false;
    isOwner = false;
    capacity = null;
    scope = null;
    state = nextState;
};
const publish = () => mp.gui.emmit(`window.listernEvent ('phoneCarsLoad')`);

gm.events.add(clientName + "load", () => {
    cancelRetry();
    retryCount = 0;
    reset("loading");
    requestCounter = requestCounter >= 2147483647 ? 1 : requestCounter + 1;
    pendingRequest = requestCounter;
    mp.events.callRemote(serverName + "load", pendingRequest);
});

gm.events.add(clientName + "init", (vehiclesJson, _inGarage, _isOwner, infoJson, request) => {
    if (pendingRequest === null || request !== pendingRequest) return;
    cancelRetry();
    pendingRequest = null;
    reset("loading");
    try {
        const rows = JSON.parse(vehiclesJson);
        if (!Array.isArray(rows)) throw new Error("Invalid vehicle list");
        inGarage = !!_inGarage;
        isOwner = !!_isOwner;
        vehiclesList = parseRows(rows,isOwner);
        filterData = [...new Set(vehiclesList.map(car=>car.header))];
        if (typeof infoJson === "string") {
            const info = JSON.parse(infoJson);
            if (info && Number.isSafeInteger(info.scope) && info.scope > 0) scope = info.scope;
            if (info && Number.isSafeInteger(info.garageCapacity) && Number.isSafeInteger(info.garageOccupied) &&
                info.garageCapacity >= 0 && info.garageOccupied >= 0 && info.garageOccupied <= info.garageCapacity) {
                capacity = {garageCapacity:info.garageCapacity,garageOccupied:info.garageOccupied};
            }
        }
        if (scope === null) throw new Error("Missing character identity");
        state = "ready";
    } catch (_) {
        reset("error");
    }
    publish();
});

// A fast reopen/refresh is still a fresh request, never a cached reply.
gm.events.add(clientName + "retry", (request, delay) => {
    if (pendingRequest === null || request !== pendingRequest || retryTimer !== null) return;
    if (!Number.isInteger(delay) || delay < 1 || delay > 500 || retryCount >= 2) {
        cancelRetry();
        pendingRequest = null;
        reset("error");
        publish();
        return;
    }
    retryCount++;
    retryTimer = setTimeout(() => {
        retryTimer = null;
        if (pendingRequest === request) mp.events.callRemote(serverName + "load", request);
    }, delay + 25);
});
gm.events.add(clientName + "error", (request) => {
    if (pendingRequest === null || request !== pendingRequest) return;
    cancelRetry();
    pendingRequest = null;
    reset("error");
    publish();
});

rpc.register(rpcName + "filterData", () => JSON.stringify(filterData));
rpc.register(rpcName + "getCarsList", () => JSON.stringify(vehiclesList));
rpc.register(rpcName + "catalogData", () => JSON.stringify({state,cars:vehiclesList,capacity,scope,inGarage}));
rpc.register(rpcName + "inGarage", () => !!inGarage);
rpc.register(rpcName + "isOwner", () => !!isOwner);
