// The browser action carries the exact station quote it was opened with.
// A delayed old callback cannot spend a newer quote.
let currentQuote = null;
const validQuote = token => typeof token === 'string' && /^[a-f0-9]{32}$/i.test(token);
gm.events.add('openPetrol', token => {
    try {
        if (!validQuote(token) || global.menuCheck()) return;
        currentQuote = token;
        global.menuOpen();
        mp.gui.emmit(`window.stationFuelQuote=${JSON.stringify(token)}; window.router.setView("PlayerGasStation");`);
        gm.discord(translateText("Заправляется"));
    } catch (e) {
        mp.events.callRemote("client_trycatch","vehicle/petrol","openPetrol",e.toString());
    }
});
const close = () => {
    currentQuote = null;
    global.menuClose();
    mp.gui.emmit(`window.stationFuelQuote=null; window.router.setHud();`);
};
const buy = (quote, quantity) => {
    if (!validQuote(quote) || quote !== currentQuote || !Number.isInteger(quantity) || quantity <= 0) return;
    currentQuote = null;
    mp.events.callRemote('petrol.buy', quote, quantity);
    close();
};
gm.events.add('petrol', (quote, quantity) => buy(quote, quantity));
gm.events.add('petrol.full', quote => buy(quote,9999));
gm.events.add('petrol.gov', quote => buy(quote,99999));
gm.events.add('closePetrol', quote => {
    if (!validQuote(quote) || quote !== currentQuote) return;
    mp.events.callRemote("petrol.cancel",quote);
    close();
});
