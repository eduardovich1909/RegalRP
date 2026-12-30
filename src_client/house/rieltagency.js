let isOpenRieltagency = false;
let realtorToken = null;

gm.events.add('client.rieltagency.open', (buyPrice, houseData, allHouse, businessData, allBusiness, token) => {
    if (typeof token !== 'string' || !/^[0-9a-f]{32}$/.test(token)) return;
    if (global.menuCheck()) {
        mp.events.callRemote('server.rieltagency.close', token);
        return;
    }
    realtorToken = token;
    isOpenRieltagency = true;
    global.menuOpen();
    gm.discord(translateText("В риэлторском агентстве"));
    mp.gui.emmit(
        `window.router.setView("HouseRielt", {buyPrice: ${buyPrice}, houseData: '${houseData}', allHouse: ${allHouse}, businessData: '${businessData}', allBusiness: ${allBusiness}})`
    );
});

gm.events.add('client.rieltagency.close', (isServerRemote = true) => {
    if (!isOpenRieltagency)
        return;

    if (isServerRemote && realtorToken)
        mp.events.callRemote('server.rieltagency.close', realtorToken);

    realtorToken = null;
    isOpenRieltagency = false;

    global.menuClose();
    mp.gui.emmit(`window.router.setHud()`);
});

gm.events.add('client.rieltagency.buy', (id, type) => {
    if (!isOpenRieltagency || !realtorToken || !Number.isInteger(id) || id<0 || (type!==0 && type!==1)) return;
    const token=realtorToken;
    mp.events.call('client.rieltagency.close',false);
    mp.events.callRemote('server.rieltagency.buy', id, type, token);
});

gm.events.add('client.rieltagency.addRange', (houseData, businessData, token) => {
    if (!isOpenRieltagency || token!==realtorToken)
        return;
        
	mp.gui.emmit(`window.events.callEvent("cef.rieltagency.addHouse", '${houseData}')`);
	mp.gui.emmit(`window.events.callEvent("cef.rieltagency.addBusiness", '${businessData}')`);
});

let rieltagencyBlips = {}
gm.events.add('client.rieltagency.addBlip', (blipId, color, id, posX, posY, name) => {
    mp.events.call('client.rieltagency.delBlip', blipId, id);

    rieltagencyBlips [`${blipId}_${id}`] = mp.blips.new(blipId, new mp.Vector3(posX, posY), { alpha: 255, color: color, name: name });
    mp.events.call('createWaypoint', posX, posY);
});

gm.events.add('client.rieltagency.delBlip', (blipId, id) => {
    if (rieltagencyBlips [`${blipId}_${id}`]) {
        rieltagencyBlips [`${blipId}_${id}`].destroy();
        delete rieltagencyBlips [`${blipId}_${id}`];
    }
});