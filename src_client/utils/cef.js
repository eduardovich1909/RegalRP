
let cefInit = false;
let cefInitData = [];
let cefGeneration = 0;

let last_pausemenustatus = false;
let last_cursorstate = false;
let last_warningactive = false;
//mp.gui.chat.show(false);
let main_browser = null;
//main_browser.reload(true);
//const main_browser = mp.browsers.new("package://interface/index.html");
//main_browser.markAsChat();


//package://interface/local.html

const getInterfaceUrl = () => 'package://interface/index.html';

gm.events.add('client.init', async (serverId) => {
	mp.gui.cursor.visible = true;
	mp.game.ui.setPauseMenuActive(false);

	mp.gui.chat.show(false);

	if (main_browser !== null) {
		main_browser.destroy();
		cefInitData = []; // Commands for a destroyed CEF must never cross sessions.
	}
	cefInit = false;
	cefGeneration++;

	main_browser = mp.browsers.new(getInterfaceUrl (serverId));
	main_browser.markAsChat();
});

mp.gui.emmit = (execute, log = 0) => {
	try
	{
		if (log) {
			const text = `[cef debug] ${execute}`;
			if (cefInit) main_browser.execute(`console.log(${JSON.stringify(text)})`);
			else cefInitData.push(`console.log(${JSON.stringify(text)})`);
			//if (cefInit) 
			//	mp.gui.chat.push(text);
		}
		if (cefInit) main_browser.execute (execute);
		else cefInitData.push (execute);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "utils/cef", "mp.gui.emmit", e.toString());
	}
}

mp.gui.json = (name, json) => {
	try
	{
		if (cefInit) 
			main_browser.execute (`${name}('${JSON.stringify (json)}')`);
		else 
			cefInitData.push (execute);
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "utils/cef", "mp.gui.emmit", e.toString());
	}
}


//mp.gui.execute (`window.location='package://interface/index.html'`, false);

// A delayed event from a destroyed browser may request a probe, but only
// the currently mounted browser can receive and acknowledge its generation.
gm.events.add("client:AuthInit", () => {
    if (main_browser && !cefInit)
        main_browser.execute(`window.regalAuthBridgeOffer?.(${cefGeneration})`);
});

gm.events.add("client:AuthBridgeReady", (generation) => {
    if (!main_browser || cefInit || generation !== cefGeneration)
        return;

    cefInit = true;
    const pending = cefInitData;
    cefInitData = [];
    pending.forEach(execute => mp.gui.emmit(execute));

    // The browser receives this after its queued commands. It, not a timer,
    // knows when the initial authorization/queue screen is actually ready.
    main_browser.execute("window.regalAuthBridgeFlushed?.()");
});
gm.events.add("client:OnBrowserInit", () => {
	try
	{
		// Исправляем баг с курсором в меню паузы
		if (last_pausemenustatus == false && mp.game.ui.isPauseMenuActive())
		{
			last_pausemenustatus = true;
			last_cursorstate = mp.gui.cursor.visible;
			mp.gui.cursor.visible = false;
		}
		else if(last_pausemenustatus == true && !mp.game.ui.isPauseMenuActive())
		{
			last_pausemenustatus = false;
			mp.gui.cursor.visible = last_cursorstate;
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "utils/cef", "client:OnBrowserInit", e.toString());
	}
    
});

global.IsJsonString = (str) => {
    try 
	{
        JSON.parse(str);
    } 
	catch (e) 
	{
        return false;
    }
    return true;
}
