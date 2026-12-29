// MATS //
let cargoToken = null;
function cancelCargoMenu() {
    const token = cargoToken;
    cargoToken = null;
    if (token) mp.events.callRemote("server.fraccargo.cancel", token);
}
function chooseCargo(act, direction) {
    global.menuClose();
    mp.gui.emmit('window.router.setHud()');
    const kind = {1:1, 2:1, 3:2, 4:3}[act];
    if (!kind) { cancelCargoMenu(); return; }
    const token = cargoToken;
    cargoToken = null;
    if (token) mp.events.callRemote("server.fraccargo.draft", token, kind, direction);
}
gm.events.add('matsOpen', (isArmy, isMed, token) => {
    try {
        if (global.menuCheck()) return;
        cancelCargoMenu();
        cargoToken = typeof token === "string" && /^[a-f0-9]{32}$/i.test(token) ? token : null;
        global.menuOpen();
        mp.gui.emmit(`window.router.setView("FractionsMats", {isArmy: ${isArmy}, isMed: ${isMed}})`);
    }
    catch (e) {
        mp.events.callRemote("client_trycatch", "fractions/mats", "matsOpen", e.toString());
    }
});
gm.events.add('matsL', act => {
    try { chooseCargo(act, 1); }
    catch (e) { mp.events.callRemote("client_trycatch", "fractions/mats", "matsL", e.toString()); }
});
gm.events.add('matsU', act => {
    try { chooseCargo(act, 2); }
    catch (e) { mp.events.callRemote("client_trycatch", "fractions/mats", "matsU", e.toString()); }
});
