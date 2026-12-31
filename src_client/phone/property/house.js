const
    clientName = "client.phone.house.",
    rpcName = "rpc.phone.house.",
    serverName = "server.phone.house.";

let expectedHouse=null;
gm.events.add(clientName + "load", (houseId) => {
    if(!Number.isSafeInteger(houseId)||houseId<0)return;
    expectedHouse=houseId;houseData={};menuAccess=[];residentsData={};garagesData={};houseFurnitures=[];
    paidFlagTokens=Object.create(null);furnitureTokens=Object.create(null);residentTokens=Object.create(null);
    mp.events.callRemote(serverName + "load",houseId);
});

let menuAccess = {};
let residentsData = {};
let houseData = {};
let garagesData = {};
let houseFurnitures = [];
let paidFlagTokens=Object.create(null);
let furnitureTokens=Object.create(null);
let residentTokens=Object.create(null);
const readResidentOffers=raw=>{residentTokens=Object.create(null);try{for(const [name,actions] of Object.entries(JSON.parse(raw||"{}"))){const valid=Object.create(null);for(const action of name==="$self"?["leave"]:["isPark","isFurniture","dell"])if(typeof actions[action]==="string"&&/^[a-f0-9]{32}$/i.test(actions[action]))valid[action]=actions[action];residentTokens[name]=valid;}}catch{}};
const residentAction=(name,action)=>{const token=residentTokens[name]?.[action];if(token){residentTokens=Object.create(null);mp.events.callRemote("server.house.resident.confirm",token,name,action);}};

let isCloseRemote = false;

gm.events.add(clientName + "init", (_menuAccess, carsData, _residentsData, _houseData, housePos, _garagesData, _houseFurnitures, upgradeOffers, garageOffer, furnitureOffers, residentOffers) => {
    let candidate;try{candidate=JSON.parse(_houseData);}catch{return;}
    if((expectedHouse!==null||candidate?.id!==undefined)&&candidate?.id!==expectedHouse)return;
    menuAccess = JSON.parse(_menuAccess)
    residentsData = JSON.parse(_residentsData);
    houseData = candidate;
    garagesData = JSON.parse(_garagesData);
    houseFurnitures = JSON.parse(_houseFurnitures);
    mp.events.call("client.garage.upgrade.offer",garageOffer);
    paidFlagTokens=Object.create(null);furnitureTokens=Object.create(null);readResidentOffers(residentOffers);
    try{const offers=JSON.parse(furnitureOffers||"{}");for(const [key,value] of Object.entries(offers))if((key==="shop"||/^(0|[1-9][0-9]*)$/.test(key))&&typeof value==="string"&&/^[a-f0-9]{32}$/i.test(value))furnitureTokens[key]=value;}catch{}
    try{const offers=JSON.parse(upgradeOffers||"{}");for(const action of ["1","2"])if(typeof offers[action]==="string"&&/^[a-f0-9]{32}$/i.test(offers[action]))paidFlagTokens[action]=offers[action];}catch{}



    houseData = candidate;
    if (houseData && Object.values (houseData) && Object.values (houseData).length) {
        housePos = JSON.parse (housePos);

        houseData.area = global.getAreaName (housePos.x, housePos.y, housePos.z);
    }

    mp.gui.emmit(`window.listernEvent ('phoneHouseInit');`);


    //
    mp.events.call("client.phone.cars.houseInit", carsData, menuAccess.includes("inGarage"), menuAccess.includes("sell"));

    isCloseRemote = menuAccess.includes("inPark")
});


gm.events.add(clientName + "close", () => {//+
    if (isCloseRemote)
        mp.events.callRemote('server.house.close');

    isCloseRemote = false;
    expectedHouse=null;houseData={};menuAccess=[];
});

rpc.register(rpcName + "getStats", () => {
    return JSON.stringify(menuAccess);
});

rpc.register(rpcName + "houseData", () => {
    return JSON.stringify(houseData);
});

rpc.register(rpcName + "houseFurnitures", () => {
    return JSON.stringify(houseFurnitures);
});

rpc.register(rpcName + "residentsData", () => {
    return JSON.stringify(residentsData);
});

rpc.register(rpcName + "garagesData", () => {
    return JSON.stringify(garagesData);
});

//


gm.events.add(clientName + "fUse", (id, type) => {//+

    if (type)
        mp.events.call('client.phone.close');

    if(type===0){const token=furnitureTokens[id];furnitureTokens=Object.create(null);if(token)mp.events.callRemote('server.furniture.sell.confirm',token,id);}
    else if(type===1)mp.events.callRemote('server.house.furniture.use',id,type);
    gm.discord(translateText("Пользуется мебелью"));
});

gm.events.add(clientName + "action", (action) => {//+
    const exactHouse=houseData?.id, matches=expectedHouse===exactHouse;
    mp.events.call('client.phone.close');

    if(action==='leavehouse'){const token=residentTokens['$self']?.leave;residentTokens=Object.create(null);if(token)mp.events.callRemote('server.house.resident.leave',token);return;}
    if(Number.isSafeInteger(exactHouse)&&exactHouse>=0&&matches)mp.events.callRemote('server.house.action', action,exactHouse);
});

gm.events.add(clientName + "openPark", () => {//+
    mp.events.call('client.phone.close');

    mp.events.call('client.parking.open');
});


gm.events.add(clientName + "fBuy", (name) => {//+
    mp.events.call('client.phone.close');
    const action=name==="Домашняя аптечка"?1:name==="Сигнализация"?2:0;
    if(action){const token=paidFlagTokens[action];paidFlagTokens=Object.create(null);if(token)mp.events.callRemote('server.house.upgrade.confirm',action,token);}
    else {const token=furnitureTokens.shop;furnitureTokens=Object.create(null);if(token)mp.events.callRemote('server.furniture.cash.confirm',token,name);}
    gm.discord(translateText("Покупает мебель в дом"));
});

gm.events.add(clientName + "rAccess", (name, action) => {//+
    residentAction(name,action);
});

gm.events.add(clientName + "rDell", (name) => {//+
    mp.events.call('client.phone.close');
    residentAction(name,'dell');
});

gm.events.add(clientName+"residents.update",(raw,offers)=>{residentsData=JSON.parse(raw);readResidentOffers(offers);mp.gui.emmit(`window.listernEvent ('phoneHouseInit');`);});
