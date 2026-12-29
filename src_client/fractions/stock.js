// STOCK //!
let factionStock = false;
let factionStockToken = null;
let organizationStock = false;
let organizationStockToken = null;
function cancelOrganizationStockMenu() {
    if (!organizationStockToken) return;
    const token = organizationStockToken;
    organizationStockToken = null;
    mp.events.callRemote("server.orgstock.cash.cancel", token);
}
function chooseOrganizationStock(index, direction) {
    if (!organizationStock || index < 0 || index > 3) return false;
    const token = organizationStockToken;
    organizationStockToken = null;
    if (token) {
        if (index === 0) mp.events.callRemote("server.orgstock.cash.draft", token, direction);
        else {
            const kind = {1:3, 2:2, 3:1}[index];
            if (kind) mp.events.callRemote("server.orgstock.resource.draft", token, kind, direction);
        }
    }
    return true;
}
function cancelFactionStockMenu() {
    if (!factionStockToken) return;
    const token = factionStockToken;
    factionStockToken = null;
    mp.events.callRemote("server.fracstock.money.cancel", token);
}
function chooseFactionStock(index, direction) {
    if (!factionStock) return false;
    const token = factionStockToken;
    factionStockToken = null;
    if (token) {
        if (index === 0) mp.events.callRemote("server.fracstock.money.draft", token, direction);
        else {
            const kind = {1:3, 2:2, 3:1}[index];
            if (kind) mp.events.callRemote("server.fracstock.resource.draft", token, kind, direction);
        }
    }
    // A missing/used faction token must never fall through to org/legacy stock.
    return true;
}
gm.events.add('openStock', (data, mode, token) => {
	try 
	{
		if (global.menuCheck()) return;
        cancelFactionStockMenu();
        cancelOrganizationStockMenu();
        organizationStock = mode === "organization";
        organizationStockToken = organizationStock && typeof token === "string" && /^[a-f0-9]{32}$/i.test(token) ? token : null;
        factionStock = mode === "fraction";
        factionStockToken = factionStock && typeof token === "string" && /^[a-f0-9]{32}$/i.test(token) ? token : null;
		mp.gui.emmit(`window.router.setView("FractionsStock", '${data}');`);
		gm.discord(translateText("На фракционном складе"));
		global.menuOpen();
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "fractions/stock", "openStock", e.toString());
	}
});

gm.events.add('closeStock', () => {
	try 
	{
        cancelFactionStockMenu();
        cancelOrganizationStockMenu();
		global.menuClose();
		mp.gui.emmit(`window.router.setHud()`);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "fractions/stock", "closeStock", e.toString());
	}
});

gm.events.add('stockTake', (index) => {
	try 
	{
		global.menuClose();
		mp.gui.emmit(`window.router.setHud()`);

		if (index >= 0 && index <= 3 && chooseFactionStock(index, 1)) return;
        if (chooseOrganizationStock(index, 1)) return;
        cancelOrganizationStockMenu();
        cancelFactionStockMenu();
		switch (index) {
			case 0: //cash
                // Obsolete untyped family cash is inert.
				break;
			case 1: //healkit
                // Obsolete untyped family resource is inert.
				break;
			case 2: //weed
                // Obsolete untyped family resource is inert.
				break;
			case 3: //mats
                // Obsolete untyped family resource is inert.
				break;
			case 4: //weapons stock
				mp.events.callRemote('openWeaponStock');
				break;
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "fractions/stock", "stockTake", e.toString());
	}
});

gm.events.add('stockPut', (index) => {
	try 
	{
		global.menuClose();
		mp.gui.emmit(`window.router.setHud()`);

		if (index >= 0 && index <= 3 && chooseFactionStock(index, 2)) return;
        if (chooseOrganizationStock(index, 2)) return;
        cancelOrganizationStockMenu();
        cancelFactionStockMenu();
		switch (index) {
			case 3: //mats
                // Obsolete untyped family resource is inert.
				break;
			case 0: //cash
                // Obsolete untyped family cash is inert.
				break;
			case 1: //healkit
                // Obsolete untyped family resource is inert.
				break;
			case 2: //weed
                // Obsolete untyped family resource is inert.
				break;
			case 4: //weapons stock
				mp.events.callRemote('openWeaponStock');
				break;
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "fractions/stock", "stockPut", e.toString());
	}
});

gm.events.add('stockExit', () => {
	try 
	{
        cancelFactionStockMenu();
        cancelOrganizationStockMenu();
		global.menuClose();
		mp.gui.emmit(`window.router.setHud()`);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "fractions/stock", "stockExit", e.toString());
	}
});