// DIAL //
var vall, off;
let publicSafeToken = "";
let dialMode = "";

gm.events.add('dial', (act, val, reset, token) => {
    try
    {
        switch (act) {
            case "open":
                publicSafeToken = typeof token === "string" ? token : "";
                dialMode = publicSafeToken ? "public" : "house";
                if (reset == true) 
                {
                    mp.gui.emmit('window.router.setHud()');
                    global.menuClose();
                }
                var off = Math.random(2, 5);

                val = val;
                off = off;
                mp.gui.emmit(
                    `window.router.setView("PlayerBreakingLock", {value: ${val}, off: ${off}})`
                );
                global.menuOpen();
                break;
            case "close":
                publicSafeToken = "";
                dialMode = "";
                mp.gui.emmit('window.router.setHud()');
                global.menuClose();
                break;
            case "call":
                if (dialMode === "public") {
                    const stageToken = publicSafeToken;
                    publicSafeToken = "";
                    dialMode = "";
                    if (stageToken && Number.isInteger(reset) && reset >= 0 && reset <= 360)
                        mp.events.callRemote('server.safe.dial', stageToken, reset);
                } else if (dialMode === "house") {
                    mp.events.callRemote('dialPress', val);
                }
                global.menuClose();
                break;
        }
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/dial", "dial", e.toString());
    }
});