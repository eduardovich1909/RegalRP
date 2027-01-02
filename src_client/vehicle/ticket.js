const {vehicleDisplayText,vehicleKeyFromHash}=require("../../shared/vehicle-identity.cjs");
const ticketModel=hash=>vehicleDisplayText(vehicleKeyFromHash(Number(hash)),mp.game.vehicle.getDisplayNameFromVehicleModel(Number(hash)));
let ticketOpen = false;
let impoundTokens=Object.create(null);

gm.events.add('client.ticket.open', (json) => {
	try
	{
		if (global.menuCheck()) return;
        json = JSON.parse (json)

        json.model = ticketModel(json.model);
		global.menuOpen();
        ticketOpen = true;
		mp.gui.emmit(`window.router.setView("FractionsTicket", '${JSON.stringify (json)}');`, 1);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "openPetrol", e.toString());
	}
});

gm.events.add('client.ticket.close', () => {
	try
	{
        if (!ticketOpen)
            return;
        ticketOpen = false;impoundTokens=Object.create(null);
		global.menuClose();
		mp.gui.emmit(`window.router.setHud();`);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "openPetrol", e.toString());
	}
});

gm.events.add('client.ticket.end', (ticketText, ticketPrice, cameraLink, isEvac) => {
	try
	{
        if (!ticketOpen)
            return;
            
        mp.events.callRemote('server.ticket.end', ticketText, ticketPrice, cameraLink, isEvac);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "openPetrol", e.toString());
	}
});

gm.events.add('client.ticket.myOpen', (json,offers) => {
	try
	{
		if (global.menuCheck()) return;
		global.menuOpen();
        ticketOpen = true;

		impoundTokens=Object.create(null);
        try{for(const [key,value] of Object.entries(JSON.parse(offers||"{}")))if(/^[1-9][0-9]*$/.test(key)&&typeof value==="string"&&/^[a-f0-9]{32}$/i.test(value))impoundTokens[key]=value;}catch{}
        json = JSON.parse (json);

		let newData = [];

		json.forEach(data => {
			if (!isNaN(Number (data.Model)))
				data.Model = ticketModel(data.Model);
            else data.Model=vehicleDisplayText(data.Model);

			newData.push(data)
		})

		mp.gui.emmit(`window.router.setView("PlayerTickets", '${JSON.stringify(newData)}');`, 1);
		gm.discord(translateText("Оплачивает штрафы"));
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "openPetrol", e.toString());
	}
});

gm.events.add('client.ticket.payment', (autoId) => {
	try
	{
        if (!ticketOpen)
            return;
            
        const token=impoundTokens[autoId];if(token){impoundTokens=Object.create(null);mp.events.callRemote('server.ticket.payment.confirm',autoId,token);}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "openPetrol", e.toString());
	}
});

gm.events.add('client.ticket.addRender', () => {
	mp.events.add("render", OnTicketRender);
});

gm.events.add('client.ticket.removeRender', () => {
	mp.events.remove("render", OnTicketRender);
});

const OnTicketRender = () => {
	try
	{
		if (!global.loggedin) return;
            
        const pPos = global.localplayer.position;
		let 
			vPos,
			dist;
		mp.vehicles.forEachInStreamRange(vehicle => {
			if (vehicle.handle !== 0 && vehicle !== global.localplayer.vehicle && vehicle.isTicket) {
				if (!vehicle.isOnScreen())
					return;
				vPos = vehicle.position;
				dist = global.vdist2(pPos, vPos);

				if (dist < 35) {
					vPos.z += getVehicleHeight (vehicle) + 1;
					vPos = mp.game.graphics.world3dToScreen2d(vPos);
                    global.DrawSprite("redage_textures_001", "ticket", [255, 255, 255, 255], vPos.x, vPos.y);

				}
			}
		});
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "vehicle/petrol", "OnTicketRender", e.toString());
	}
}