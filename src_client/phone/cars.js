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
const categories = new Set(["personal", "rent", "homeowner", "resident"]);
const statuses = new Set(["road", "occupied", "stored", "garage", "assigned", "impound", "air-service", "pending", "unavailable"]);
const categoryLabel = (category) => translateText({personal:"Личный",rent:"Аренда",homeowner:"Домовладельца",resident:"Подселённого"}[category]);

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
    reset("loading");
    mp.events.callRemote(serverName + "load");
});

gm.events.add(clientName + "init", (vehiclesJson, _inGarage, _isOwner, infoJson) => {
    reset("loading");
    try {
        const rows = JSON.parse(vehiclesJson);
        if (!Array.isArray(rows)) throw new Error("Invalid vehicle list");
        inGarage = !!_inGarage;
        isOwner = !!_isOwner;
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
                vehiclesList.push({...common,isRent:true,date:item[3],rentPrice:item[4],isJob:item[5]});
            } else {
                vehiclesList.push({...common,sqlId:item[0],isCarGarage:item[3],place:item[4],ticket:item[5],isAir:item[6],isCreate:item[7],color:item[8],sell:item[9]});
            }
            if (!filterData.includes(common.header)) filterData.push(common.header);
        }
        if (typeof infoJson === "string") {
            const info = JSON.parse(infoJson);
            if (info && Number.isSafeInteger(info.scope) && info.scope > 0) scope = info.scope;
            if (info && Number.isSafeInteger(info.garageCapacity) && Number.isSafeInteger(info.garageOccupied) &&
                info.garageCapacity >= 0 && info.garageOccupied >= 0 && info.garageOccupied <= info.garageCapacity) {
                capacity = {garageCapacity:info.garageCapacity,garageOccupied:info.garageOccupied};
            }
        }
        state = "ready";
    } catch (_) {
        reset("error");
    }
    publish();
});

gm.events.add(clientName + "error", () => {
    reset("error");
    publish();
});

rpc.register(rpcName + "filterData", () => JSON.stringify(filterData));
rpc.register(rpcName + "getCarsList", () => JSON.stringify(vehiclesList));
rpc.register(rpcName + "catalogData", () => JSON.stringify({state,cars:vehiclesList,capacity,scope,inGarage}));
rpc.register(rpcName + "inGarage", () => !!inGarage);
rpc.register(rpcName + "isOwner", () => !!isOwner);
