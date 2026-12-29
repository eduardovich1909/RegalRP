// WEAPON SHOP //
let weaponShopOpened = false;
let virtualCatalogOffer = null;
global.takeVirtualCatalogOffer = () => {
    if (!weaponShopOpened || !virtualCatalogOffer) return null;
    const token = virtualCatalogOffer;
    virtualCatalogOffer = null;
    return token;
};
gm.events.add('client.virtualcatalog.offer', token => {
    if (weaponShopOpened) virtualCatalogOffer = typeof token === 'string' && /^[0-9a-f]{32}$/.test(token) ? token : null;
});

gm.events.add('wshop', async (act, value, sub) => {
    try
    {
        if(new Date().getTime() - global.lastCheck < 50) return;
        global.lastCheck = new Date().getTime();
        
        switch (act) {
            case "cat":
                if (value == 3 || value == 4) return;
                wshop.tab = value;
                weaponShopOpened = true;
                mp.gui.emmit(`window.router.setView("BusinessWeaponShop")`);
                await global.wait(50);
                mp.gui.emmit(`window.weaponshop.setData(${value},'${JSON.stringify(wshop.data[value])}')`);
                break;
            case "buy":
                { const token = global.takeVirtualCatalogOffer(); if (token) mp.events.callRemote('server.virtualcatalog.serialized', token, Number(wshop.tab), Number(value)); }
                break;
            case "rangebuy":
                const token = global.takeVirtualCatalogOffer();
                if (token) mp.events.callRemote('server.virtualcatalog.stack', token, Number(value), Number(sub));
                break;
        }
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/weaponshop", "wshop", e.toString());
    }
});

gm.events.add('client.weaponshop.buy', (category, activeItemID) => {  
    try
    {
        if(new Date().getTime() - global.lastCheck < 50) return;
        global.lastCheck = new Date().getTime();  
        const token = global.takeVirtualCatalogOffer();
        if (token) mp.events.callRemote('server.virtualcatalog.serialized', token, Number(category), Number(activeItemID));
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/weaponshop", "client.weaponshop.buy", e.toString());
    }
});

gm.events.add('client.weaponshop.buyAmmo', (category, value) => {
    try
    {
        if(new Date().getTime() - global.lastCheck < 50) return;
        global.lastCheck = new Date().getTime();    
        const token = global.takeVirtualCatalogOffer();
        if (token) mp.events.callRemote('server.virtualcatalog.stack', token, Number(category), Number(value));
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/weaponshop", "client.weaponshop.buyAmmo", e.toString());
    }
});

global.weaponComponentPrice = 0;
gm.events.add('client.gunshop.open', async (weaponJson, ammoJson, price, token) => {
    if (global.menuCheck()) return;
    global.menuOpen();

    virtualCatalogOffer = typeof token === "string" && /^[0-9a-f]{32}$/.test(token) ? token : null;
    if (!virtualCatalogOffer) { global.menuClose(); return; }
    global.weaponComponentPrice = price;
    weaponShopOpened = true;
    mp.gui.emmit(`window.router.setView("BusinessWeaponShop")`);
    await global.wait(50); 
    mp.gui.emmit(`window.weaponshop('${weaponJson}','${ammoJson}')`);
});

gm.events.add('client.weaponshop.close', () => {
    global.binderFunctions.c_weaponshop ();
});

global.binderFunctions.c_weaponshop = () => {
    if(weaponShopOpened) {
        const token = global.takeVirtualCatalogOffer();
        if (token) mp.events.callRemote("server.virtualcatalog.close", token);
        global.menuClose();
        mp.gui.emmit(`window.router.setHud()`);
        weaponShopOpened = false;
    }
};