gm.events.add('client.parking.open', async () => {
	try
	{
        await global.awaitMenuCheck ();
        //

        global.menuOpen();
        mp.gui.emmit(
            `window.router.setView("HouseMenu")`
        );

	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "house/index", "client.house.open", e.toString());
	}
});

gm.events.add('client.parking.close', () => {//+
    mp.gui.emmit(`window.router.setHud();`);
    global.menuClose();
})

gm.events.add('client.garage.parking', (number, place) => {//+
    mp.events.callRemote('server.garage.parking', number, place);
});

//gm.events.add('client.parking.confirm', (sqlId, place) => {//+
//    mp.gui.emmit(`window.events.callEvent("cef.parking.confirm", ${sqlId}, ${place})`);
//});

gm.events.add('client.parking.updateCar', (json) => {//+
    mp.gui.emmit(`window.events.callEvent("cef.parking.carsData", '${json}')`);
    mp.gui.emmit(`window.events.callEvent("cef.parking.confirm")`);
});

gm.events.add('client.vehicle.action', (number, action) => {//+
    if (action === "sell")
        mp.events.call('client.house.close');

    mp.events.callRemote('server.vehicle.action', number, action);
});

let garageUpgradeToken=null;
gm.events.add('client.garage.upgrade.offer', token=>{garageUpgradeToken=typeof token==="string"&&/^[a-f0-9]{32}$/i.test(token)?token:null;});
gm.events.add('client.garage.update', () => {//+
    mp.events.call('client.house.close');
    const token=garageUpgradeToken;garageUpgradeToken=null;if(token)mp.events.callRemote('server.garage.upgrade.confirm',token);
});

//

let stateHouseOffer = null;
gm.events.add('client.houseinfo.open', (data, token) => {//+
    if (global.menuCheck()) return;

    if (stateHouseOffer) mp.events.callRemote('server.house.statebuy.cancel', stateHouseOffer);
    stateHouseOffer = typeof token === "string" && /^[a-f0-9]{32}$/i.test(token) ? token : null;
    global.menuOpen();
    gm.discord(translateText("Присматривает дом"));
    
    mp.gui.emmit(
        `window.router.setView("HouseBuy", '${data}')`
    );
});

gm.events.add('client.houseinfo.close', () => {//+
    if (stateHouseOffer) mp.events.callRemote('server.house.statebuy.cancel', stateHouseOffer);
    stateHouseOffer = null;
    global.menuClose();
    mp.gui.emmit(`window.router.setHud()`);
});

gm.events.add('client.houseinfo.action', (action) => {//+
    if (action === 'buy') {
        const token = stateHouseOffer;
        stateHouseOffer = null;
        mp.events.call('client.houseinfo.close');
        if (token) mp.events.callRemote('server.house.statebuy', token);
        return;
    }
    mp.events.call('client.houseinfo.close');
    if (action === 'int') mp.events.callRemote('server.houseinfo.action', action);
});

//////////////////////

let furnitureCashToken=null;
const validFurnitureToken=x=>typeof x==="string"&&/^[a-f0-9]{32}$/i.test(x)?x:null;
gm.events.add('client.furniture.cash.offer', token=>{furnitureCashToken=validFurnitureToken(token);});
gm.events.add('client.furniture.open', (json,token) => {//+
    if (global.menuCheck()) return;
    global.menuOpen();
    furnitureCashToken=validFurnitureToken(token);
    gm.discord(translateText("Присматривает мебель"));
    mp.gui.emmit(
        `window.router.setView("HouseFurniture", '${json}')`
    );
});

gm.events.add('client.furniture.buy', (name, type) => {//+
    if(type===1)mp.events.callRemote('server.furniture.buy',name,1);
    else if(type===0){if(furnitureCashToken){const token=furnitureCashToken;furnitureCashToken=null;mp.events.callRemote('server.furniture.cash.confirm',token,name);}else mp.events.call("notify",1,9,translateText("Откройте магазин мебели заново"),3000);}
});

gm.events.add('client.furniture.close', () => {//+
    furnitureCashToken=null;
    global.menuClose();
    mp.gui.emmit(`window.router.setHud()`);
});

//


gm.events.add('client.vehicleair.open', (json) => {//+
    if (global.menuCheck()) return;
    global.menuOpen();
    gm.discord(translateText("В магазине вертолётов"));
    mp.gui.emmit(
        `window.router.setView("VehicleAir", '${json}')`
    );
});

gm.events.add('client.vehicleair.exit', () => {//+
    mp.gui.emmit(`window.router.setHud();`);
    global.menuClose();
})