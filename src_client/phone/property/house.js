const registerPropertyRead=(name,fn)=>{rpc.register(name,fn);if(typeof global!=="undefined"){global.regalPropertyReads??=Object.create(null);global.regalPropertyReads[name.slice("rpc.phone.".length)]=fn;}};
const
    clientName = "client.phone.house.",
    rpcName = "rpc.phone.house.",
    serverName = "server.phone.house.";

let expectedHouse=null,houseRequest=0,expectedRequest=0,expectedActor=null;
const tabletHouse=()=>typeof global!=="undefined"&&global.isTabletOpen===true;
const exactHouseActor=()=>expectedActor===null||global.regalUiActor===expectedActor;
const validHouseDetail=()=>expectedHouse!==null&&houseData?.id===expectedHouse&&exactHouseActor();
const closeSurface=()=>tabletHouse()?global.closeTablet():mp.events.call('client.phone.close');
let residentPending=null,revision=0,residentResult=null;
const clearResidentState=()=>{residentPending=null;residentResult=null;residentTokens=Object.create(null);};
gm.events.add(clientName + "load", (houseId) => {
    if(!Number.isSafeInteger(houseId)||houseId<0)return;
    if(expectedRequest>0&&expectedHouse!==null)mp.events.callRemote('server.tablet.house.close',expectedHouse,expectedRequest);
    expectedRequest=tabletHouse()?++houseRequest:0;expectedActor=tabletHouse()?global.regalUiActor:null;
    expectedHouse=houseId;houseData={};menuAccess=[];residentsData={};garagesData={};houseFurnitures=[];
    mp.events.call("client.garage.upgrade.offer",null);
    paidFlagTokens=Object.create(null);furnitureTokens=Object.create(null);clearResidentState();revision++;
    if(expectedRequest>0)mp.events.callRemote("server.tablet.house.load",houseId,expectedRequest);
    else mp.events.callRemote(serverName + "load",houseId);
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
const residentAction=(name,action)=>{
    if(residentPending||!validHouseDetail()||!houseData.isOwner||!menuAccess.includes("roommates")||!Object.hasOwn(residentsData,name))return;
    const token=residentTokens[name]?.[action];if(!token)return;
    residentPending={token,id:houseData.id,scope:houseData.scope};residentResult=null;residentTokens=Object.create(null);
    mp.events.callRemote("server.house.resident.confirm",token,name,action);
    mp.gui.emmit(`window.listernEvent ('phoneHouseInit');`);
};

let isCloseRemote = false;

gm.events.add(clientName + "init", (_menuAccess, carsData, _residentsData, _houseData, housePos, _garagesData, _houseFurnitures, upgradeOffers, garageOffer, furnitureOffers, residentOffers,request=0) => {
    let candidate;try{candidate=JSON.parse(_houseData);}catch{return;}
    if(expectedHouse===null||candidate?.id!==expectedHouse||typeof candidate?.isOwner!=="boolean"||request!==expectedRequest||!exactHouseActor()||(expectedActor!==null&&candidate.scope!==expectedActor))return;
    menuAccess = JSON.parse(_menuAccess)
    residentsData = JSON.parse(_residentsData);
    houseData = candidate;
    garagesData = JSON.parse(_garagesData);
    houseFurnitures = JSON.parse(_houseFurnitures);
    mp.events.call("client.garage.upgrade.offer",garageOffer);
    paidFlagTokens=Object.create(null);furnitureTokens=Object.create(null);clearResidentState();readResidentOffers(residentOffers);revision++;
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
    if(expectedRequest>0&&expectedHouse!==null)mp.events.callRemote('server.tablet.house.close',expectedHouse,expectedRequest);
    else if (isCloseRemote&&exactHouseActor())mp.events.callRemote('server.house.close');

    isCloseRemote = false;
    mp.events.call("client.garage.upgrade.offer",null);
    expectedHouse=null;expectedRequest=0;expectedActor=null;houseData={};menuAccess=[];residentsData={};garagesData={};houseFurnitures=[];paidFlagTokens=Object.create(null);furnitureTokens=Object.create(null);clearResidentState();revision++;
});

registerPropertyRead(rpcName + "getStats", () => {
    return JSON.stringify(menuAccess);
});

// Single coherent snapshot, capability names only: never expose one-use tokens to CEF.
registerPropertyRead(rpcName + "snapshot", () => JSON.stringify({
    houseData,menuAccess,residentsData,revision,residentResult,residentPending:!!residentPending,
    residentActions:Object.fromEntries(Object.entries(residentTokens).map(([name,actions])=>[name,Object.keys(actions)])),
    upgradeActions:Object.keys(paidFlagTokens).map(Number)
}));

registerPropertyRead(rpcName + "houseData", () => {
    return JSON.stringify(houseData);
});

registerPropertyRead(rpcName + "houseFurnitures", () => {
    return JSON.stringify(houseFurnitures);
});

registerPropertyRead(rpcName + "residentsData", () => {
    return JSON.stringify(residentsData);
});

registerPropertyRead(rpcName + "garagesData", () => {
    return JSON.stringify(garagesData);
});

//


gm.events.add(clientName + "fUse", (id, type) => {//+

    if(!validHouseDetail())return;
    if (type)
        closeSurface();

    if(type===0){const token=furnitureTokens[id];furnitureTokens=Object.create(null);if(token)mp.events.callRemote('server.furniture.sell.confirm',token,id);}
    else if(type===1)mp.events.callRemote('server.house.furniture.use',id,type);
    gm.discord(translateText("Пользуется мебелью"));
});

gm.events.add(clientName + "action", (action) => {//+
    const exactHouse=houseData?.id, matches=validHouseDetail();
    // Capture the leave token before closing the current phone scope.
    if(action==='leavehouse'){const token=residentTokens['$self']?.leave;residentTokens=Object.create(null);if(token&&matches){closeSurface();mp.events.callRemote('server.house.resident.leave',token);}return;}
    closeSurface();
    if(Number.isSafeInteger(exactHouse)&&exactHouse>=0&&matches)mp.events.callRemote('server.house.action', action,exactHouse);
});

gm.events.add(clientName + "openPark", () => {//+
    if(!validHouseDetail())return;
    closeSurface();

    mp.events.call('client.parking.open');
});


gm.events.add(clientName + "fBuy", (name) => {//+
    if(!validHouseDetail())return;
    const action=name==="Домашняя аптечка"?1:name==="Сигнализация"?2:0;
    if(action){const token=paidFlagTokens[action];paidFlagTokens=Object.create(null);if(token){closeSurface();mp.events.callRemote('server.house.upgrade.confirm',action,token);}}
    else {const token=furnitureTokens.shop;furnitureTokens=Object.create(null);if(token){closeSurface();mp.events.callRemote('server.furniture.cash.confirm',token,name);}}
    gm.discord(translateText("Покупает мебель в дом"));
});

gm.events.add(clientName + "rAccess", (name, action) => {//+
    residentAction(name,action);
});

gm.events.add(clientName + "rDell", (name) => {//+
    residentAction(name,'dell');
});

gm.events.add(clientName+"residents.update",(raw,offers,id,scope,token,ok)=>{
    if(!validHouseDetail()||!residentPending||residentPending.token!==token||residentPending.id!==id||residentPending.scope!==scope||expectedHouse!==id||houseData.id!==id||houseData.scope!==scope||typeof ok!=="boolean")return;
    let data;try{data=JSON.parse(raw);}catch{return;}
    if(!data||typeof data!=="object"||Array.isArray(data))return;
    residentsData=data;readResidentOffers(offers);residentPending=null;residentResult=ok;revision++;
    mp.gui.emmit(`window.listernEvent ('phoneHouseInit');`);
});
