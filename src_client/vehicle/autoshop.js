// AUTO SHOP //
let autoColors = [translateText("Черный"), translateText("Белый"), translateText("Красный"), translateText("Оранжевый"), translateText("Желтый"), translateText("Зеленый"), translateText("Голубой"), "Синий", translateText("Фиолетовый")];
let autoModels = null;

let buyMetodName = "";
let familyPurchaseToken = null;
let personalPurchaseToken = null;
let showroomActionSent = false;
let showroomModelReady = false;
let showroomSelection = 0;
let showroomCurrentIndex = 0;
let showroomUiRequest = 0;
let showroomPreviewValid = false;
const quoteFor = (quotes, model) => quotes && Object.prototype.hasOwnProperty.call(quotes, model) && Number.isSafeInteger(quotes[model]) && quotes[model] > 0 ? quotes[model] : null;
const reportShowroomReady = () => mp.gui.emmit(`window.authShop && window.authShop.ready(${showroomCurrentIndex}, ${showroomModelReady}, ${showroomUiRequest});`);

let colors = {};
colors[translateText("Черный")] = [0, 0, 0];
colors[translateText("Белый")] = [225, 225, 225];
colors[translateText("Красный")] = [230, 0, 0];
colors[translateText("Оранжевый")] = [255, 115, 0];
colors[translateText("Желтый")] = [240, 240, 0];
colors[translateText("Зеленый")] = [0, 230, 0];
colors[translateText("Голубой")] = [0, 205, 255];
colors["Синий"] = [0, 0, 230];
colors[translateText("Фиолетовый")] = [190, 60, 165];

let auto = {
    model: null,
    color: null,
    entity: null,
}

let selectSpawn = 0;

const spawnCar = [
	[-973.6858, -3005.5195, 14.035086, 60.0],
]

global.AirCarList = [
	mp.game.joaat("akula"),
	mp.game.joaat("annihilator"),
	mp.game.joaat("annihilator2"),
	mp.game.joaat("buzzard"),
	mp.game.joaat("buzzard2"),
	mp.game.joaat("cargobob"),
	mp.game.joaat("cargobob2"),
	mp.game.joaat("cargobob3"),
	mp.game.joaat("cargobob4"),
	mp.game.joaat("frogger"),
	mp.game.joaat("frogger"),
	mp.game.joaat("havok"),
	mp.game.joaat("hunter"),
	mp.game.joaat("maverick"),
	mp.game.joaat("savage"),
	mp.game.joaat("seasparrow"),
	mp.game.joaat("seasparrow2"),
	mp.game.joaat("seasparrow3"),
	mp.game.joaat("skylift"),
	mp.game.joaat("supervolito"),
	mp.game.joaat("supervolito2"),
	mp.game.joaat("swift"),
	mp.game.joaat("swift2"),
	mp.game.joaat("valkyrie"),
	mp.game.joaat("valkyrie2"),
	mp.game.joaat("volatus"),
]


const getSpawn = (hashModel) => {

	let isAir = global.AirCarList.includes(hashModel);
	/*AirCarList.forEach((model) => {
		if (hashModel === mp.game.joaat(model))
			isAir = true;
	})*/

	if (!isAir) {
		isAir = selectSpawn !== 0;
		selectSpawn = 0;
	} else {
		isAir = selectSpawn !== 1;
		selectSpawn = 1;
	}

	return isAir;
}

gm.events.add('auto', async (act, index, uiRequest) => {
	try
	{
		if (act!=="model"&&(auto.entity == null || !mp.vehicles.exists(auto.entity))) return;
		switch (act) {
            case "model": {
                if (showroomActionSent || !Number.isInteger(index) || !autoModels?.[index] || !Number.isSafeInteger(uiRequest) || uiRequest<=showroomUiRequest || uiRequest>2147483647) return;
                showroomUiRequest=uiRequest;
                const request = ++showroomSelection;
                const entity = auto.entity;
                const model = autoModels[index].modelName;
                showroomModelReady = false;
                if(!entity||!mp.vehicles.exists(entity)){showroomPreviewValid=false;reportShowroomReady();return;}
                // Returning to the original car cancels a pending load immediately.
                if(showroomPreviewValid&&showroomCurrentIndex===index&&auto.model===model){showroomModelReady=true;reportShowroomReady();return;}
                try {
                    const loaded = await global.loadModel(model);
                    if (request !== showroomSelection || showroomActionSent || auto.entity !== entity || !mp.vehicles.exists(entity)) return;
                    if (loaded) {
                        showroomPreviewValid=false;
                        entity.model = mp.game.joaat(model);
                        auto.model = model;
                        showroomCurrentIndex = index;
                        const pos = spawnCar[selectSpawn];
                        const posZ = mp.game.gameplay.getGroundZFor3dCoord(pos[0], pos[1], pos[2], 0.0, false);
                        entity.setCoordsNoOffset(pos[0],pos[1],posZ+0.45,false,false,false);
                        entity.setRotation(0,0,pos[3],2,true);
                        entity.setOnGroundProperly();
                        entity.setForwardSpeed(0);
                        const rgb=colors[auto.color];
                        if(rgb){entity.setCustomPrimaryColour(...rgb);entity.setCustomSecondaryColour(...rgb);}
                        showroomPreviewValid=true;
                    }
                } finally {
                    if (request === showroomSelection && !showroomActionSent && auto.entity === entity) {
                        showroomModelReady = showroomPreviewValid && mp.vehicles.exists(entity);
                        reportShowroomReady();
                    }
                }
                break;
            }
			case "color":
                if (showroomActionSent || !showroomModelReady || !Number.isInteger(index) || !autoColors[index]) return;
				auto.color = autoColors[index];
				auto.entity.setCustomPrimaryColour(colors[autoColors[index]][0], colors[autoColors[index]][1], colors[autoColors[index]][2]);
				auto.entity.setCustomSecondaryColour(colors[autoColors[index]][0], colors[autoColors[index]][1], colors[autoColors[index]][2]);
				break;
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "auto", e.toString());
	}
});

gm.events.add('buyAuto', (id) => {
	try
	{
        if (showroomActionSent || !showroomModelReady) return;

		global.lastCheck = new Date().getTime();
        showroomActionSent = true;
		if (Number(id) === 2) {
            const token = familyPurchaseToken; familyPurchaseToken = null; personalPurchaseToken = null;
            if (token) mp.events.callRemote("server.carroom.organization.buy", token, auto.model, auto.color);
            else mp.events.callRemote("carroomCancel");
        } else if (buyMetodName === "carroomBuy" || buyMetodName === "AutoroomGosBuy" || buyMetodName === "AutoroomGosDonateBuy") {
            const token = personalPurchaseToken; personalPurchaseToken = null; familyPurchaseToken = null;
            if (Number(id) === 1 && token) mp.events.callRemote("server.carroom.personal.buy", token, auto.model, auto.color);
            else mp.events.callRemote("carroomCancel");
        } else {
            personalPurchaseToken = null; familyPurchaseToken = null;
            mp.events.callRemote("carroomCancel");
        }
		destroyAutoShop ();
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "buyAuto", e.toString());
	}
});

gm.events.add('closeAuto', () => {
	try
	{
        if (showroomActionSent) return;

		global.lastCheck = new Date().getTime();
        showroomActionSent = true;
        personalPurchaseToken = null;
		familyPurchaseToken = null;
		mp.events.callRemote('carroomCancel');
		destroyAutoShop ();
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "closeAuto", e.toString());
	}
});

gm.events.add('testDrive', (type) => {
	try
	{
		if(showroomActionSent || !showroomModelReady || ![1,2].includes(Number(type))) return;

		global.lastCheck = new Date().getTime(); 
		showroomActionSent=true;familyPurchaseToken=null;personalPurchaseToken=null;
        mp.events.callRemote('testDrive', auto.model, auto.color, type);
		destroyAutoShop ();
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "testDrive", e.toString());
	}
});

gm.events.add('startTestDrive', async (vehicle) => {
	try
	{
		if (!vehicle) return;
		await global.IsLoadEntity (vehicle);//TODO
		mp.events.call('notify', 1, 9, translateText("Вы получили транспортное средство на тест-драйв. Тест-драйв будет окончен через 2 минуты или при выходе из транспортного средства."), 10000);
		if (vehicle && vehicle.handle !== 0)
			global.localplayer.setIntoVehicle(vehicle.handle, -1);
		//global.FadeScreen (false, 1500);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "startTestDrive", e.toString());
	}
});

gm.events.add('setIntoVehicle', async (vehicle, seat, callRemote = false) => {
	try
	{
		await global.IsLoadEntity (vehicle);
		if (vehicle && vehicle.handle !== 0) {
			global.localplayer.setIntoVehicle(vehicle.handle, seat);
			if (callRemote && typeof callRemote === "string")
				mp.events.callRemote(callRemote);
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "setIntoVehicle", e.toString());
	}
});

const destroyAutoShop = () => {
	try
	{
		showroomSelection++;showroomModelReady=false;showroomPreviewValid=false;
        global.menuClose();
		mp.gui.emmit(`window.router.setHud();`);
		global.cameraManager.stopCamera ();
		spectateInfo = false;
		if (auto.entity == null) return;
		auto.entity.destroy();
		auto.entity = null;
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "destroyAutoShop", e.toString());
	}
};

let spectateInfo = false;

gm.events.add('openAuto', async (models, prices, gosPrices, bagageSlots, _buyMetodName, isDonate = false, token = null, personalToken = null, title = "Автосалон", familyQuotes = "{}", personalQuotes = "{}") => {
    if (global.menuCheck()) return;
    showroomSelection++;showroomModelReady=false;showroomPreviewValid=false;showroomCurrentIndex=0;showroomUiRequest=0;
    personalPurchaseToken = typeof personalToken === "string" && /^[a-f0-9]{32}$/i.test(personalToken) ? personalToken : null;
    showroomActionSent = false;
    familyPurchaseToken = typeof token === "string" && /^[a-f0-9]{32}$/i.test(token) ? token : null;
	try
	{
		buyMetodName = _buyMetodName;
		mp.gui.emmit(`window.router.setView("BusinessAutoShop");`);
		gm.discord(translateText("В автосалоне"));
		models = JSON.parse(models);
		prices = JSON.parse(prices);
		gosPrices = JSON.parse(gosPrices);
		bagageSlots = JSON.parse(bagageSlots);
        familyQuotes = JSON.parse(familyQuotes);
        personalQuotes = JSON.parse(personalQuotes);
		autoModels = [];
		models.forEach((value, index) => {
			autoModels = [
				...autoModels, {
					index: index,
					modelName: value,
					price: prices[index],
					gosPrice: gosPrices[index],
					speed: (mp.game.vehicle.getVehicleModelMaxSpeed(mp.game.joaat(value)) * 3.6).toFixed(1),
					boost: (mp.game.vehicle.getVehicleModelAcceleration(mp.game.joaat(value))).toFixed(2),
					seat: Math.max(0, Math.round(mp.game.vehicle.getVehicleModelMaxNumberOfPassengers(mp.game.joaat(value)))+1),
                    invslots: bagageSlots[index],
                    familyPrice: familyPurchaseToken ? quoteFor(familyQuotes,value) : null,
                    personalPrice: personalPurchaseToken ? quoteFor(personalQuotes,value) : null
				}
			];
		});
		//const isUpdate = getSpawn (mp.game.joaat(autoModels[0].modelName));
		global.localplayer.position = new mp.Vector3(spawnCar [selectSpawn] [0], spawnCar [selectSpawn] [1], spawnCar [selectSpawn] [2]);
		await global.wait(50);
		mp.gui.emmit(`window.authShop.data(${JSON.stringify(JSON.stringify(autoModels))}, ${Boolean(isDonate)}, ${JSON.stringify(title)});`);
        if(!autoModels.length){mp.events.callRemote("carroomCancel");destroyAutoShop();return;}
		auto.entity = mp.vehicles.new(mp.game.joaat(autoModels[0].modelName), new mp.Vector3(spawnCar [selectSpawn] [0], spawnCar [selectSpawn] [1], spawnCar [selectSpawn] [2]), {
			heading: spawnCar [selectSpawn] [3],
			numberPlate: 'AUTOROOM',
			alpha: 255,
			color: [[0, 0, 0], [0, 0, 0]],
			locked: false,
			engine: false,
			dimension: localplayer.dimension
		});
		auto.entity.setInvincible(true);
		await global.IsLoadEntity (auto.entity);//TODO
		auto.entity.setInvincible(true);

		if (auto.entity && auto.entity.handle !== 0)
			global.localplayer.setIntoVehicle(auto.entity.handle, -1);

		auto.entity.freezePosition(true);

		auto.entity.setRotation(0, 0, spawnCar [selectSpawn] [3], 2, true);
		auto.entity.setDirtLevel(0.0);
		
		auto.color = autoColors[0];
		auto.model = autoModels[0].modelName;
		global.createCamera ("autoshop", auto.entity);
		global.menuOpen();
        showroomPreviewValid=true;showroomModelReady=true;reportShowroomReady();
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/autoshop", "openAuto", e.toString());
	}
});