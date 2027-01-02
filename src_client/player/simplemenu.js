let stType = -1;
let bagRedeemToken = "";
let marketMode=false,marketOffers=new Map(),marketLastClick=new Map();
const clearMarket=()=>{marketMode=false;marketOffers.clear();marketLastClick.clear();};
const readMarketOffers=json=>{
    try {
        const rows=JSON.parse(json);
        if(!Array.isArray(rows))return;
        const counts=new Map();
        for(const row of rows)if(row&&Number.isSafeInteger(row.Id))counts.set(row.Id,(counts.get(row.Id)||0)+1);
        for(const row of rows){
            if(!row||!Number.isSafeInteger(row.Id)||row.Id<0||counts.get(row.Id)!==1||!Number.isInteger(row.ItemId)||typeof row.Price!=="string"||!/^\d+\$$/.test(row.Price)||!Number.isSafeInteger(Number(row.Price.slice(0,-1)))||Number(row.Price.slice(0,-1))<=0||typeof row.Name!=="string")continue;
            const special=row.ItemId===0&&(row.Name==="Сим-карта"||row.Name==="Лотерейный билет");
            if(row.ItemId===0&&!special)continue;
            marketOffers.set(row.Id,special);
        }
    }catch{}
};

gm.events.add('client.sm.open', async (title, titleIcon, json) => {
    try
    {
        if (global.menuCheck()) return;
        mp.gui.emmit(`window.router.setView("BusinessMenu")`);
        global.menuOpen()
        stType = 0;
        await global.wait(50); 
        mp.gui.emmit(`window.smOpen('${title}', '${titleIcon}', 'blue', '${json}', 1);`);
        gm.discord(translateText("Закупается"));
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.open", e.toString());
    }
});

gm.events.add('client.sm.openBagRedemption', async (json, redeemToken) => {
    try
    {
        if (global.menuCheck() || typeof redeemToken !== "string" || !/^[0-9a-f]{32}$/i.test(redeemToken)) return;
        mp.gui.emmit(`window.router.setView("BusinessMenu")`);
        global.menuOpen();
        stType = 1;
        clearMarket();
        bagRedeemToken = redeemToken;
        await global.wait(50);
        if (stType !== 1 || bagRedeemToken !== redeemToken) return;
        mp.gui.emmit(`window.smOpen(...${JSON.stringify(["Приём игровых сумок","inv-item-briefcase","green",json])});`);
        gm.discord('Сдаёт игровую сумку');
    }
    catch (e)
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.openBagRedemption", e.toString());
    }
});

gm.events.add('client.sm.openShop', async (json,bizType) => {
    try
    {
        if (global.menuCheck()) return;
        mp.gui.emmit(`window.router.setView("BusinessMenu")`);
        global.menuOpen()
        stType = 2;
        clearMarket();
        const burgerMode=bizType===8;
        marketMode=bizType===0||burgerMode;
        if(marketMode)readMarketOffers(json);
        await global.wait(50);
        mp.gui.emmit(`window.smOpen(...${JSON.stringify([translateText("Магазин"),"sm-icon-logo-shop","green",json,0,marketMode,burgerMode])});`);
        gm.discord(burgerMode?'Заказывает еду':marketMode?'Закупается в 24/7':'Закупается');
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.openShop", e.toString());
    }
});

gm.events.add('client.sm.openSaluteShop', async (json) => {
    try
    {
        if (global.menuCheck()) return;
        mp.gui.emmit(`window.router.setView("BusinessMenu")`);
        global.menuOpen()
        stType = 3;
        await global.wait(50); 
        mp.gui.emmit(`window.smOpen('${translateText("Магазин фейерверков")}', 'inv-item-Firework4', 'green', '${json}');`);
        gm.discord('Покупает салюты');
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.openSaluteShop", e.toString());
    }
});

gm.events.add('client.sm.openHuntingShop', async (json) => {
    try
    {
        if (global.menuCheck()) return;
        mp.gui.emmit(`window.router.setView("BusinessMenu")`);
        global.menuOpen()
        stType = 4;
        await global.wait(50); 
        mp.gui.emmit(`window.smOpen('${translateText("Охотничий магазин")}', 'inv-item-pickaxe1', 'green', '${json}');`);
        gm.discord(translateText("В магазине охотника"));
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.openHuntingShop", e.toString());
    }
});

gm.events.add('client.sm.click', (id) => {
    try
    {
        switch (stType) {
            case 0: //Фракционный обработчик
                mp.events.callRemote('server.sm.fraction', id);
                break;
            case 1: // Сдача игровой сумки
                if (id === 0 || id === "0") {
                    const token = bagRedeemToken;
                    bagRedeemToken = "";
                    if (token) mp.events.callRemote('server.sm.black.redeem', token);
                }
                break;
            case 2: //Магазин
                if(!marketMode)mp.events.callRemote('server.sm.shop', id);
                break;
            case 3: //Магазин
                mp.events.callRemote('server.sm.saluteShop', id);
                break;
            case 4: //Охотничий магазин
                mp.events.callRemote('server.sm.huntingShop', id);
                break;
        }
    }
    catch (e) 
    {
        mp.events.callRemote("client_trycatch", "player/simplemenu", "client.sm.click", e.toString());
    }
});

// Only the approved market interface can use this entrypoint; the
// authoritative server still checks the exact active shop quote and wallet.
gm.events.add('client.sm.marketBuy',id=>{
    if(stType!==2||!marketMode||!Number.isSafeInteger(id)||!marketOffers.has(id))return;
    const now=Date.now(),last=marketLastClick.get(id);
    if(last!==undefined&&now-last<500)return;
    const singleUse=marketOffers.get(id);
    if(singleUse)marketOffers.delete(id);
    marketLastClick.set(id,now);
    mp.events.callRemote('server.sm.shop',id);
});

gm.events.add('client.sm.exit', () => {
    if (stType === 1 && bagRedeemToken) mp.events.callRemote('server.sm.black.redeem.cancel', bagRedeemToken);
    bagRedeemToken = "";
    stType = -1;
    clearMarket();
    mp.gui.emmit(`window.router.setHud();`);
    global.menuClose();
})
