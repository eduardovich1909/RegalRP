require('./rewardslist')


global.gamemenu = false;
global.myStats = false;

let openOtherToggled = false;
let DropIntervalId = 0;

global.pInt = (value) => {
    value = Math.round(value);
    return !value ? 0 : value;
}


// Keep one native menu lifecycle, but two distinct CEF routes. The I key
// never exposes the character-menu tabs; F2 opens only the character menu.
let menuMode = null;
let activeRequest=0,lastActiveRequest=0;
const requestActiveItem=(force=false)=>{
    if(menuMode!=="inventory")return;
    const now=Date.now();
    if(!force&&now-lastActiveRequest<2000)return;
    lastActiveRequest=now;
    activeRequest=activeRequest>=2147483647?1:activeRequest+1;
    mp.events.callRemote("server.gamemenu.inventory.active",activeRequest);
};
gm.events.add("client.inventory.ActiveItem",(request,slot,id)=>{
    if(menuMode!=="inventory"||request!==activeRequest||!Number.isInteger(slot)||!Number.isInteger(id)||slot< -1||slot>=3||id<0)return;
    mp.gui.emmit(`window.events.callEvent("cef.inventory.ActiveItem", ${slot}, ${id});`);
});
const toBool = value => value === true || value === 1 || String(value).toLowerCase() === "true";
const updateVitals = () => {
    if (menuMode !== "inventory") return;
    const player = global.localplayer;
    if (!player) return;
    // RAGE native getHealth convention may report 0..100 or GTA's 100..200.
    const rawHealth = Number(player.getHealth());
    const rawArmor = Number(player.getArmour());
    if (!Number.isFinite(rawHealth) || !Number.isFinite(rawArmor)) return;
    const clamp = value => Math.max(0, Math.min(100, Math.round(value)));
    const health = clamp(rawHealth > 100 ? rawHealth - 100 : rawHealth);
    mp.gui.emmit(`window.events.callEvent("cef.inventory.Vitals", ${health}, ${clamp(rawArmor)});`);
};

const OpenGameMenu = (mode = "inventory", page = "Stats", force = false) => {
    try {
        if (global.tableInFocus && !force) return;
        if (global.gamemenu && menuMode === mode) {
            if (force) return;
            if (mode === "character" && page !== "Stats") {
                mp.gui.emmit(`window.gameMenuView(${JSON.stringify(page)});`);
                return;
            }
            global.binderFunctions.GameMenuClose();
            return;
        }
        if (!global.loggedin || global.chatActive || global.editing || global.cuffed || global.isDeath === true ||
            global.isDemorgan === true || global.attachedtotrunk || (!global.gamemenu && global.menuCheck()) ||
            (global.inAirsoftLobby !== undefined && global.inAirsoftLobby >= 0)) return;

        if (global.gamemenu && menuMode === "inventory" && mode === "character") {
            mp.events.callRemote("server.gamemenu.inventory.close");
            mp.gui.emmit(`window.events.callEvent("cef.inventory.Close");`);
            mp.gui.emmit(`window.accountStore.otherStatsData('{}');`);
            global.myStats = false;
            openOtherToggled = false;
        }
        if (!global.myStats) global.regalRequestProfileStats();
        const starting = !global.gamemenu;
        if (menuMode === "character" && mode !== "character") {
            mp.events.call("client.battlepass.f2.cancel");
            mp.events.call("client.donate.f2.cancel");
        }
        menuMode = mode;
        global.gamemenu = true;
        mp.gui.emmit(`window.router.updateStatic(${JSON.stringify(mode === "inventory" ? "PlayerInventory" : "PlayerGameMenu")});`);
        if (mode === "character") {
            mp.events.call("client.regal.rewards.prewarm");
            mp.events.call("client.regal.battlepass.prewarm");
            mp.events.call("client.regal.store.prewarm");
            mp.events.call("client.regal.reports.prewarm");
            mp.gui.emmit(`window.gameMenuView(${JSON.stringify(page)});`);
        }
        if (starting) global.menuOpen(true);
        mp.events.call("sounds.playInterface", "inventory/open_inv", 0.005);
        gm.discord(translateText(mode === "inventory" ? "Исследует инвентарь" : "Изучает меню персонажа"));
        if (mode === "inventory") {
            mp.gui.emmit(`window.events.callEvent("cef.inventory.UpdateSpecialVars", ${Boolean(global.localplayer.vehicle)});`);
            updateVitals();
            mp.gui.emmit(`window.events.callEvent("cef.inventory.ActiveItem", -1, 0);`);
            requestActiveItem(true);
            getDrops();
        }
    } catch (e) {
        mp.events.callRemote("client_trycatch", "inventory/index", "OpenGameMenu", e.toString());
    }
};
global.binderFunctions.InventoryOpen = () => OpenGameMenu("inventory");
global.binderFunctions.CharacterMenuOpen = (page = "Stats") => OpenGameMenu("character", typeof page === "string" ? page : "Stats");
global.binderFunctions.GameMenuOpen = global.binderFunctions.InventoryOpen;
global.binderFunctions.CharacterMenuActive = () => global.gamemenu && menuMode === "character";

gm.events.add(global.renderName["500ms"], () => {
    getDrops();
    updateVitals();
    requestActiveItem();
    if (menuMode === "character" && global.gamemenu && !global.myStats) global.regalRequestProfileStats();
});

const getDrops = () => {
	try
	{
		if (openOtherToggled) return;
        else if (global.localplayer.vehicle) return;
		else if (!global.gamemenu || menuMode !== "inventory") return;
		let DropsObject = [];

		const playerPosition = global.localplayer.position;
		
		let
			distance,
			jsonData,
			Index = 0;

		mp.objects.forEachInStreamRangeItems(object => {
            if (object && mp.objects.exists(object) && object['dropData']) {
				distance = mp.game.gameplay.getDistanceBetweenCoords(playerPosition.x, playerPosition.y, playerPosition.z, object.position.x, object.position.y, object.position.z, true);
				if (distance < 3) {
					jsonData = object['dropData'];
					if (jsonData && jsonData.ItemId) {						
						jsonData.Index = Index;
						jsonData.remoteId = object.remoteId;

						DropsObject = [
							...DropsObject,
							jsonData
						]
						Index++;
					}
				}
            }
        });

        if (DropsObject.length > 0) {
            mp.gui.emmit(`window.events.callEvent("cef.inventory.InitOtherData", 8, ${JSON.stringify(translateText("На земле"))}, ${JSON.stringify(JSON.stringify(DropsObject))}, ${DropsObject.length})`);
        } else {
            mp.gui.emmit(`window.events.callEvent("cef.inventory.InitOtherData", 0)`);
        }
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "inventory/index", "getDrops", e.toString());
	}
}

gm.events.add("client.inventory.InitBackpack", (maxSlot, json, use) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.InitMyData", ${maxSlot}, ${JSON.stringify(json)}, ${toBool(use)})`);
});

gm.events.add("client.inventory.InitData", (json, use) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.InitData", ${JSON.stringify(json)}, ${toBool(use)})`);
});

gm.events.add("client.inventory.InitOtherData", (otherId, otherName, json, maxSlot, itemId, isArmyCar, isMyTent) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.InitOtherData", ${JSON.stringify(otherId)}, ${JSON.stringify(otherName)}, ${JSON.stringify(json)}, ${JSON.stringify(maxSlot)}, ${JSON.stringify(String(itemId ?? ""))}, ${toBool(isArmyCar)}, ${toBool(isMyTent)})`);
    openOtherToggled = true;
    OpenGameMenu("inventory", "Stats", true);
});

gm.events.add("client.inventory.SlotToPrice", (json) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.SlotToPrice", ${JSON.stringify(json)})`);
});

gm.events.add("client.inventory.OtherClose", () => {
    mp.events.callRemote('server.gamemenu.inventory.otherclose');
    openOtherToggled = false;
    getDrops ();
});

gm.events.add("client.inventory.InitTradeData", (Name, id) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.InitTradeData", ${JSON.stringify(Name)}, ${JSON.stringify(id)})`);
    
    openOtherToggled = true;
    OpenGameMenu("inventory", "Stats", true);
});

gm.events.add("client.inventory.UpdateSlot", (Location, SlotId, json, isInfo) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.UpdateSlot", ${JSON.stringify(Location)}, ${SlotId}, ${JSON.stringify(json)}, ${toBool(isInfo)})`);
});

gm.events.add("client.inventory.TradeUpdate", (status, id) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.TradeUpdate", ${status}, ${JSON.stringify(id)})`);
});

gm.events.add("client.inventory.tradeMoney", (name, value, id) => {
    mp.gui.emmit(`window.events.callEvent("cef.inventory.tradeMoney", ${JSON.stringify(name)}, ${JSON.stringify(value)}, ${JSON.stringify(id)})`);
});

gm.events.add("client.inventory.Close", () => {
    global.binderFunctions.GameMenuClose ();
});

gm.events.add("client.inventory.Open", async () => {
    global.myStats = true;
      
    await global.wait(50);
    OpenGameMenu("inventory", "Stats", true);
});

const validMoveRequest = request => Number.isSafeInteger(request) && request>0 && request<=2147483647;
gm.events.add("client.gamemenu.inventory.move", (selectArrayName, selectIndex, hoverArrayName, hoverIndex, request) => {
    if (!validMoveRequest(request)) return;
    mp.events.callRemote('server.gamemenu.inventory.move', String(selectArrayName), global.pInt(selectIndex), String(hoverArrayName), global.pInt(hoverIndex),request);
});
gm.events.add("client.gamemenu.inventory.move.stack", (selectArrayName, selectIndex, hoverArrayName, hoverIndex, count, request) => {
    if (!validMoveRequest(request)) return;
    mp.events.callRemote('server.gamemenu.inventory.move.stack', String(selectArrayName), global.pInt(selectIndex), String(hoverArrayName), global.pInt(hoverIndex), global.pInt(count),request);
});
gm.events.add("client.inventory.MoveDone",request=>{
    if(validMoveRequest(request))mp.gui.emmit(`window.events.callEvent("cef.inventory.MoveDone", ${request});`);
});
gm.events.add("client.inventory.resync",request=>{
    if(global.loggedin&&validMoveRequest(request))mp.events.callRemote("server.gamemenu.inventory.resync",request);
});

gm.events.add("client.gamemenu.inventory.use", (ArrayName, Index) => {
    mp.events.callRemote('server.gamemenu.inventory.use', String(ArrayName), global.pInt (Index));
});

gm.events.add("client.gamemenu.inventory.drop", (ArrayName, Index) => {
	let position = global.localplayer.position;
	position.z = mp.game.gameplay.getGroundZFor3dCoord(position.x, position.y, position.z, 0.0, false);
    mp.events.callRemote('server.gamemenu.inventory.drop', String(ArrayName), global.pInt (Index), position.z);
});

gm.events.add("client.gamemenu.inventory.stack", (ArrayName, Index, id, value) => {
    mp.events.callRemote('server.gamemenu.inventory.stack', String(ArrayName), global.pInt (Index), global.pInt (id), global.pInt (value));
});

gm.events.add("client.gamemenu.inventory.buy", (ArrayName, Index, value) => {
    mp.events.callRemote('server.gamemenu.inventory.buy', String(ArrayName), global.pInt (Index), global.pInt (value));
});

gm.events.add("client.gamemenu.inventory.trade", (status, id) => {
    mp.events.callRemote('server.gamemenu.inventory.trade', global.pInt (status), String(id));
});

gm.events.add("client.gamemenu.inventory.tradeMoney", (value, id) => {
    mp.events.callRemote('server.gamemenu.inventory.tradeMoney', global.pInt (value), String(id));
});

gm.events.add("client.gamemenu.inventory.toput", (ArrayName, Index) => {
    mp.events.callRemote('server.gamemenu.inventory.toput', String(ArrayName), global.pInt (Index));
});

gm.events.add("client.gamemenu.inventory.nearby", (remoteId) => {
	const object = mp.objects.atRemoteId(remoteId);
	if (object && object.doesExist() && object.handle) {
    	mp.events.callRemote('server.raise', object);
	}
});

gm.events.add("checkClientSpecialVars", () => {
	if (!global.menuCheck()) return;
	mp.gui.emmit(`window.events.callEvent("cef.inventory.UpdateSpecialVars", ${global.localplayer.vehicle ? true : false})`);
});


global.binderFunctions.GameMenuClose = (toggled = true) => {
	try
	{
		if (!global.gamemenu) return; 
    
		DropIntervalId = 0;
		if (toggled) {
			mp.events.callRemote('server.gamemenu.inventory.close');
			mp.gui.emmit(`window.accountStore.otherStatsData ('{}')`);
		}
		global.myStats = false;
		mp.gui.emmit(`window.router.setHud();`);
		mp.gui.emmit(`window.events.callEvent("cef.inventory.Close")`);
		global.gamemenu = false;
        menuMode = null;
        mp.events.call("client.battlepass.f2.cancel");
        mp.events.call("client.donate.f2.cancel");
		global.menuClose();
		openOtherToggled = false;
		mp.events.call("sounds.playInterface", "inventory/open_inv", 0.005);
		mp.events.call('client.everydayawards.close');
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "inventory/index", "global.binderFunctions.GameMenuClose", e.toString());
	}
}

global.GetItemData = (entity) => {
	try
	{
		if (entity == null || entity.type != "object" || !mp.objects.exists(entity)) return;
		if (entity['dropData'] && entity['dropData'].ItemId != undefined) {				
			mp.gui.emmit(`window.hudItem.drop (${entity['dropData'].ItemId}, ${entity['dropData'].Count}, '${entity['dropData'].Data}')`);
		} //else if () {
		//	ObjectName
		//}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "inventory/index", "global.GetItemData", e.toString());
	}
}

global.GetItem = (ItemId) => {
	mp.gui.emmit(`window.isItem([${ItemId}])`);
}

global.GetItems = (ItemsId) => {
	mp.gui.emmit(`window.isItem('${JSON.stringify(ItemsId)}')`);
}