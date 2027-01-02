const {normalizeSenderId,systemSender,phoneName}=require("../../shared/phone-integrity.cjs");
/***
 * Blacklist - [Number - int...]
 *
 */

/***
 * Messages - {}
 *      [Number - int] - {}
 *          Time - DateTime
 *          Type - Tynyint
 *          Text - Text
 *          Data - Text
 */

global.phoneData = { }

require("./gps/index.js");
require("./taxi/index.js");
require("./mechanic/index.js");
require("./message.js");
require("./call.js");
require("./gallery");
require("./weather.ts");
require("./news");
require("./property/index");
require("./recents");
require("./cars");
require("./job/index");
require("./settings");
require("./bank");
require("./forbes");
require("./notify");
require("./auction");

require('./camera/index');
require("./phoneAnim");
require("./tinder");

const
    clientName = "client.phone.",
    rpcName = "rpc.phone.",
    serverName = "server.phone.";


global.phoneSound = (id, name, volume = 0.25, loop = false) => {
    mp.events.call("sounds.playAmbient", "cloud/sound/iphone/" + name, {
        id: id,
        volume: volume,
        loop: loop
    });
}

global.isPhoneOpen = false;
gm.events.add(clientName + "finger", (direction) => {
    mp.game.mobile.moveFinger(direction);
})


global.binderFunctions.openPlayerMenu = () => {// configured phone key
    mp.events.call(clientName + "open")
};

// F3 is an independent HUD panel: no physical phone, phone animation or SIM required.
global.isNavigationOpen = false;
global.navigationSession = 0;
let navigationPending=false;
const navigationBlocked = () => !global.loggedin || !global.navigationCatalogAllowed() || global.chatActive || global.editing ||
    global.cuffed || global.isDeath === true || global.isDemorgan === true ||
    global.attachedtotrunk || global.phoneCameraOpen || global.isPhoneOpen;
function closeNavigation(token=global.navigationSession) {
    if (!global.isNavigationOpen || token!==global.navigationSession) return;
    global.isNavigationOpen = false;
    mp.gui.emmit(`window.regalNavigation.setOpen(false, ${token})`);
    if (global.menuOpened) global.menuClose();
}
function tryOpenNavigation(){
    if(navigationBlocked()||global.menuCheck()){navigationPending=false;return;}
    const snapshot=global.navigationCatalogForOpen();
    if(snapshot===null)return;
    navigationPending=false;
    global.menuOpen(true);
    global.isNavigationOpen=true;
    global.navigationSession++;
    mp.gui.emmit(`window.regalNavigation.setOpen(true, ${global.navigationSession}, ${JSON.stringify(snapshot)})`);
}
global.binderFunctions.openNavigation = () => {
    if (global.isNavigationOpen) {closeNavigation();return;}
    if(navigationPending){navigationPending=false;return;}
    if(navigationBlocked()||global.menuCheck())return;
    navigationPending=true;tryOpenNavigation();
};
gm.events.add("toslots",()=>{navigationPending=false;closeNavigation();});
gm.events.add("client.character.selection.accepted",()=>{navigationPending=false;closeNavigation();});
gm.events.add('client.navigation.close',token=>{if(Number.isSafeInteger(token))closeNavigation(token);});
gm.events.add('client.navigation.inputFocus',(token,toggled)=>{
    if (!global.isNavigationOpen || token!==global.navigationSession || typeof toggled !== 'boolean') return;
    global.menuOpen(!toggled);
});
gm.events.add('render',()=>{
    if(navigationPending)tryOpenNavigation();
    if(!global.isNavigationOpen)return;
    if(navigationBlocked()||!global.menuOpened){closeNavigation();return;}
    // CEF keyboard events can be absent while the game control is disabled.
    if(mp.game.controls?.isDisabledControlJustReleased?.(0,200))closeNavigation();
});

let inFocus = false;
gm.events.add(clientName + "inputFocus", (toggled) => {
    if (!global.isPhoneOpen)
        return;

    inFocus = toggled;
    global.menuOpen(!inFocus);
});

let phoneOpenAntiFlood = 0;

gm.events.add(clientName + "open", (initialPage = "mainmenu") => {
    if (!global.loggedin || global.chatActive || global.editing || global.cuffed || global.isDeath == true || global.isDemorgan == true || global.attachedtotrunk || inFocus || phoneOpenAntiFlood > Date.now() || global.phoneCameraOpen) return;

    if (!global.isPhoneOpen) {
        if (global.menuCheck()) return;
        mp.events.callRemote(serverName + "open");
        global.menuOpen(true);
        global.isPhoneOpen = true;
        mp.events.call(clientName + "gallery.open");
        mp.events.call(clientName + "cars.open");
        mp.gui.emmit(`window.hudStore.isHudNewPhone (true, ${JSON.stringify(initialPage === "taxi" ? "taxi" : "mainmenu")})`);
        if (global.localplayer.cSen !== "cphone_call") {
            mp.game.mobile.createMobilePhone(0);
            mp.game.mobile.setMobilePhoneScale(0);
        }
        phoneOpenAntiFlood = Date.now() + 500;

    } else if (global.menuCheck())
        mp.events.call(clientName + "close");
});

gm.events.add(clientName + "close", () => {
    if (!global.isPhoneOpen)
        return;

    phoneOpenAntiFlood = Date.now() + 500;

    inFocus = false;
    global.isPhoneOpen = false;
    mp.events.call(clientName + "gallery.close");
    mp.events.call(clientName + "property.close");
    mp.events.call(clientName + "cars.close");
    mp.gui.emmit(`window.hudStore.isHudNewPhone (false)`);
    mp.events.callRemote(serverName + "close");
    global.menuClose();

    if (global.localplayer.cSen === "cphone_base")
        nativeInvoke ("DESTROY_MOBILE_PHONE");
});

/***
 * contacts - {}
 *      [Number - int]: Name - String (50)
 *
 */

const defaultContacts = {
    112: {
        Name: translateText("Полиция"),
        Avatar: "cloud/contacts/police.svg",
        IsSystem: true
    },
    911: {
        Name: translateText("Больница"),
        Avatar: "cloud/contacts/ems.svg",
        IsSystem: true
    },
    333: {
        Name: translateText("Механик"),
        Avatar: "cloud/contacts/mech.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },
    228: {
        Name: translateText("Такси"),
        Avatar: "cloud/contacts/taxi.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    101: {
        Name: "REGAL RP",
        Avatar: "cloud/contacts/ra.svg",
        IsSystem: true,
        DefaultMessage: translateText("Привет! :cowboy_hat_face: Сюда ты можешь отправить найденный бонус-код или промо-код и сразу получить свои бонусы. Просто пришли его в ответном сообщении! :gift: :gift: :gift:")
    },

    4386: {
        Name: translateText("Банк"),
        Avatar: "cloud/contacts/bank.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999999: {
        Name: translateText("Информатор"),
        Avatar: "cloud/contacts/inform.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999998: {
        Name: translateText("Склад"),
        Avatar: "cloud/contacts/sklad.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999997: {
        Name: translateText("Аукцион"),
        Avatar: "cloud/contacts/auc.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999996: {
        Name: "News",
        Avatar: "cloud/contacts/news.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999995: {
        Name: translateText("Арендатор"),
        Avatar: "cloud/contacts/rent.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999994: {
        Name: translateText("Палатка"),
        Avatar: "cloud/contacts/tent.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999993: {
        Name: translateText("Подсказки"),
        Avatar: "cloud/contacts/help.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },

    99999992: {
        Name: "Tinder",
        Avatar: "cloud/contacts/tinder.svg",
        IsSystem: true,
        IsNotShow: true,
        NoSend: true
    },
    99999991: {
        Name: "Прямой эфир",
        Avatar: "cloud/contacts/efir.svg",
        IsSystem: true,
        IsNotShow: false,
        NoSend: false
    },
}


const freshContacts=()=>Object.fromEntries(Object.entries(defaultContacts).map(([id,value])=>[id,{...value}]));
phoneData.contacts = freshContacts();

gm.events.add(clientName + "initContacts", (json) => {
    phoneData.contacts = freshContacts();
    global.resetPhoneNotifications?.();

    try { json = JSON.parse(json); } catch { return; }
    for (const [key,value] of Object.entries(json||{})) {
        const number=normalizeSenderId(key),name=phoneName(value?.[0]);
        if(number===null||systemSender(number)||!name)continue;
        phoneData.contacts[number]={Name:name,Avatar:typeof value[1]==='string'&&value[1].length<=4096?value[1]:''};
    }
});

phoneData.blackList = [];
gm.events.add(clientName + "initBalckList", (json) => {
    phoneData.blackList = JSON.parse(json);
});

//********************* Functions

global.getContact = (number) => {
    number=normalizeSenderId(number);
    if(number===null)return {Name:"Неизвестный",Number:null,Avatar:null,IsAdded:false};
    let rContactData = {
        Name: number.toString(),
        Number: number,
        IsBlackList: phoneData.blackList.includes (number),
        Avatar: null,
        IsAdded: false
    }

    const contactData = phoneData.contacts [number];
    if (typeof contactData === "object") {
        rContactData = {
            ...rContactData,
            ...contactData,
        }

        rContactData.IsAdded = true;
    }

    return rContactData;
}

const getContacts = () => {
    let contactsData = []
    Object.keys (phoneData.contacts).forEach((number) => {
        contactsData.push({
            ...getContact (number),
            Number: number
        });
    });

    let rContactsData = [];
    contactsData.forEach((data) => {
        const letterName = data.Name[0].toUpperCase();
        const index = rContactsData.findIndex(ld => ld.Name === letterName);

        if (index === -1) {
            const letterData = {
                Name: letterName,
                List: []
            };

            letterData.List.push(data)

            rContactsData.push(letterData);
        } else {

            rContactsData[index].List.push(data);
        }

    });

    return rContactsData;
}
//

gm.events.add(clientName + "addContact", (number, name, avatar) => {
    number=normalizeSenderId(number);name=phoneName(name);
    if(number===null||systemSender(number)||!name||typeof avatar!=="string"&&avatar!=null||typeof avatar==="string"&&avatar.length>4096)return;
    avatar=avatar||"";
    if (typeof phoneData.contacts [number] !== "object") {
        phoneData.contacts [number] = {
            Name: name,
            Avatar: avatar
        }
        mp.events.callRemote(serverName + "addContact", number, name, avatar);
    }
});

gm.events.add(clientName + "updateContact", (number, name, avatar) => {
    number=normalizeSenderId(number);name=phoneName(name);
    if(number===null||systemSender(number)||!name||typeof avatar!=="string"&&avatar!=null||typeof avatar==="string"&&avatar.length>4096)return;
    avatar=avatar||"";
    if (typeof phoneData.contacts [number] === "object") {
        phoneData.contacts [number] = {
            Name: name,
            Avatar: avatar
        };
        mp.events.callRemote(serverName + "updateContact", number, name, avatar);
    }
});

gm.events.add(clientName + "dellContact", (number) => {
    number=normalizeSenderId(number);if(number===null||systemSender(number))return false;
    if (typeof phoneData.contacts [number] === "object") {
        delete phoneData.contacts [number];
        mp.events.callRemote(serverName + "dellContact", number);
    }
});

rpc.register(rpcName + "getContacts", () => {
    return JSON.stringify (getContacts ());
});

rpc.register(rpcName + "getContact", (number) => {
    return JSON.stringify (getContact (number));
});

//

rpc.register(rpcName + "addBlackList", (number) => {;
    const index = phoneData.blackList.findIndex(n => n === number);
    if (index === -1) {
        phoneData.blackList.push(number);
        mp.events.callRemote(serverName + "addBlackList", number);
        return true;
    }
    return false;
});

rpc.register(rpcName + "dellBlackList", (number) => {
    const index = phoneData.blackList.findIndex(n => n === number);
    if (index !== -1) {
        phoneData.blackList.splice(index, 1);
        mp.events.callRemote(serverName + "dellBlackList", number);
        return true;
    }
    return false;
});

rpc.register(rpcName + "dellContact", (number) => {
    number=normalizeSenderId(number);if(number===null||systemSender(number))return false;
    if (typeof phoneData.contacts [number] === "object") {
        delete phoneData.contacts [number];
        mp.events.callRemote(serverName + "dellContact", number);
        return true;
    }
    return false;
});

//




//Messages