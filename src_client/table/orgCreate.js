const
    clientName = "client.org.create.",
    rpcName = "rpc.org.create.",
    serverName = "server.org.create.";

let isOpenCreateOrg = false;
let organizationCreationToken = null;
let organizationCreationPrice = null;
const validCreationToken = token => typeof token === "string" && /^[a-f0-9]{32}$/i.test(token);

gm.events.add(clientName + "init", (price, token) => {
    if (!validCreationToken(token)) return;
    if (isOpenCreateOrg) {
        organizationCreationToken = token;
        if (organizationCreationPrice !== price) mp.gui.emmit(`window.router.setView("FractionsCreate", ${price})`);
        organizationCreationPrice = price;
        return;
    }
    if (global.menuCheck()) return;
    organizationCreationToken = token;
    organizationCreationPrice = price;

    global.menuOpen();
    isOpenCreateOrg = true;

    mp.gui.emmit(`window.router.setView("FractionsCreate", ${price})`);


});

gm.events.add(clientName + "retry", token => {
    if (isOpenCreateOrg && validCreationToken(token)) organizationCreationToken = token;
});

gm.events.add(clientName + "close", () => {
    if (!isOpenCreateOrg) return;
    if (organizationCreationToken) mp.events.callRemote(serverName + "cancel", organizationCreationToken);
    organizationCreationToken = null;
    organizationCreationPrice = null;

    global.menuClose();
    mp.gui.emmit('window.router.setHud()');
    isOpenCreateOrg = false;
});

gm.events.add(clientName + "buy", (isCrime, orgName) => {
    if (!global.antiFlood("table.missionUse", 500))
        return;

    if (!isOpenCreateOrg || !organizationCreationToken) return;
    const token = organizationCreationToken;
    organizationCreationToken = null;
    mp.events.callRemote(serverName + "confirm", token, isCrime, orgName);
});