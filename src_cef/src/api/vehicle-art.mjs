import {vehicleIdentity} from './vehicle-identity.mjs';
// Exact factual model metadata for the configured REGAL rental catalog.
// Reference: DurtyFree/gta-v-data-dumps vehicles.json, commit
// b65684e00f689fdec405c5f1055322c802d3c895; see docs/vehicle-art.md.
// Names and model keys only, no copied vehicle stats or source code.
const models = Object.freeze({
    "airbus": ["Airport Bus", null, null],
    "asea": ["Asea", "declasse", "Declasse"],
    "avisa": ["Avisa", "kraken", "Kraken"],
    "bagger": ["Bagger", "western-motorcycle", "Western Motorcycle Company"],
    "bati2": ["Bati 801RR", "pegassi", "Pegassi"],
    "benson": ["Benson", "vapid", "Vapid"],
    "bf400": ["BF400", "nagasaki", "Nagasaki"],
    "bifta": ["Bifta", "bf", "BF"],
    "blazer": ["Blazer", "nagasaki", "Nagasaki"],
    "bmwm5": ["BMW M5 F90", null, "BMW"],
    "bmx": ["BMX", null, null],
    "btype3": ["Roosevelt Valor", "albany", "Albany"],
    "bus": ["Bus", null, null],
    "buzzard2": ["Buzzard", null, null],
    "caracara2": ["Caracara 4x4", "vapid", "Vapid"],
    "chimera": ["Chimera", "nagasaki", "Nagasaki"],
    "cliffhanger": ["Cliffhanger", "western-motorcycle", "Western Motorcycle Company"],
    "coach": ["Dashound", null, null],
    "cognoscenti": ["Cognoscenti", "enus", "Enus"],
    "comet4": ["Comet Safari", "pfister", "Pfister"],
    "coquette4": ["Coquette D10", "invetero", "Invetero"],
    "cruiser": ["Cruiser", null, null],
    "cuban800": ["Cuban 800", null, null],
    "daemon2": ["Daemon Custom", "western-motorcycle", "Western Motorcycle Company"],
    "dinghy": ["Dinghy", "nagasaki", "Nagasaki"],
    "dodo": ["Dodo", "mammoth", "Mammoth"],
    "dubsta3": ["Dubsta 6x6", "benefactor", "Benefactor"],
    "duster": ["Duster", null, null],
    "enduro": ["Enduro", "dinka", "Dinka"],
    "everon": ["Everon", "karin", "Karin"],
    "faggio": ["Faggio Sport", "pegassi", "Pegassi"],
    "faggio2": ["Faggio", "pegassi", "Pegassi"],
    "fcr": ["FCR 1000", "pegassi", "Pegassi"],
    "fixter": ["Fixter", null, null],
    "frogger": ["Frogger", null, null],
    "havok": ["Havok", "nagasaki", "Nagasaki"],
    "hexer": ["Hexer", "lcc", "LCC"],
    "hotring": ["Hotring Sabre", "declasse", "Declasse"],
    "hustler": ["Hustler", "vapid", "Vapid"],
    "italirsx": ["Itali RSX", "grotti", "Grotti"],
    "jb7002": ["JB 700W", "dewbauchee", "Dewbauchee"],
    "jetmax": ["Jetmax", "shitzu", "Shitzu"],
    "longfin": ["Longfin", "shitzu", "Shitzu"],
    "luxor": ["Luxor", "buckingham", "Buckingham"],
    "mammatus": ["Mammatus", null, null],
    "manchez": ["Manchez", "maibatsu", "Maibatsu"],
    "marquis": ["Marquis", "dinka", "Dinka"],
    "maverick": ["Maverick", null, null],
    "microlight": ["Ultralight", "nagasaki", "Nagasaki"],
    "miljet": ["Miljet", "buckingham", "Buckingham"],
    "mower": ["Lawn Mower", null, null],
    "nero2": ["Nero Custom", "truffade", "Truffade"],
    "nimbus": ["Nimbus", "buckingham", "Buckingham"],
    "omnis": ["Omnis", "obey", "Obey"],
    "paragon": ["Paragon R", "enus", "Enus"],
    "patriot": ["Patriot", "mammoth", "Mammoth"],
    "patriot2": ["Patriot Stretch", "mammoth", "Mammoth"],
    "pbus2": ["Festival Bus", null, null],
    "pounder": ["Pounder", "mtl", "MTL"],
    "primo": ["Primo", "albany", "Albany"],
    "rallytruck": ["Dune", "mtl", "MTL"],
    "retinue": ["Retinue", "vapid", "Vapid"],
    "romero": ["Romero Hearse", "chariot", "Chariot"],
    "sanchez": ["Sanchez (livery)", "maibatsu", "Maibatsu"],
    "scorcher": ["Scorcher", null, null],
    "seabreeze": ["Seabreeze", "western-company", "Western Company"],
    "seashark": ["Seashark", "speedophile", "Speedophile"],
    "seasparrow": ["Sea Sparrow", null, null],
    "seasparrow2": ["Sparrow", null, null],
    "shamal": ["Shamal", "buckingham", "Buckingham"],
    "shotaro": ["Shotaro", "nagasaki", "Nagasaki"],
    "speeder": ["Speeder", "pegassi", "Pegassi"],
    "squalo": ["Squalo", "shitzu", "Shitzu"],
    "stafford": ["Stafford", "enus", "Enus"],
    "stockade": ["Stockade", "brute", "Brute"],
    "stretch": ["Stretch", "dundreary", "Dundreary"],
    "stryder": ["Stryder", "nagasaki", "Nagasaki"],
    "submersible2": ["Kraken", null, null],
    "sugoi": ["Sugoi", "dinka", "Dinka"],
    "sultan2": ["Sultan Classic", "karin", "Karin"],
    "suntrap": ["Suntrap", "shitzu", "Shitzu"],
    "superd": ["Super Diamond", "enus", "Enus"],
    "supervolito2": ["SuperVolito Carbon", "buckingham", "Buckingham"],
    "surge": ["Surge", "cheval", "Cheval"],
    "swift": ["Swift", "buckingham", "Buckingham"],
    "taxi": ["Taxi", null, null],
    "terbyte": ["Terrorbyte", "benefactor", "Benefactor"],
    "toro": ["Toro", "lampadati", "Lampadati"],
    "tribike": ["Whippet Race Bike", null, null],
    "tribike3": ["Tri-Cycles Race Bike", null, null],
    "tropic": ["Tropic", "shitzu", "Shitzu"],
    "tyrant": ["Tyrant", "overflod", "Overflod"],
    "vapidse": ["vapidse", null, null],
    "velum": ["Velum", null, null],
    "verus": ["Verus", "dinka", "Dinka"],
    "vestra": ["Vestra", "buckingham", "Buckingham"],
    "veto": ["Veto Classic", "dinka", "Dinka"],
    "volatus": ["Volatus", "buckingham", "Buckingham"],
    "washington": ["Washington", "albany", "Albany"],
    "weevil": ["Weevil", "bf", "BF"],
    "windsor2": ["Windsor Drop", "enus", "Enus"],
    "zentorno": ["Zentorno", "pegassi", "Pegassi"],
});
export const rentalArtModelKeys = Object.freeze(Object.keys(models));
// Verified owned model artwork, not a configured rental entry.
const ownedModels=Object.freeze({"t20":["T20",null,null]});

// Only verified existing legacy artwork is eligible as a local fallback.
// The older faggio.png is not safe for the exact faggio (Sport) spawn key,
// and komoda.png duplicates sugoi.png, so neither is reused as a guess.
const legacyRentPhotos = new Set(["asea", "primo", "retinue", "sugoi", "surge", "washington"]);
const validModel = /^[a-z0-9_]{1,64}$/;
const validBrand = /^[a-z0-9-]{1,64}$/;

/** Read-only display metadata. Never use display names to send rental requests.
 * Unknown model / artwork returns null; there is no arbitrary remote fetch.
 * An exact packaged cloud asset always wins over an existing verified fallback.
 */
export function getVehicleArt(rawModel, assets = globalThis.window?.regalAssets) {
    const normalized = typeof rawModel === "string" ? rawModel.trim().toLowerCase() : "";
    if (!validModel.test(normalized)) {
        return {model: null, name: "Неизвестная модель", isRL:false, brandKey: null, brandName: null, logo: null, photo: null};
    }
    const model = normalized;
    const entry = Object.prototype.hasOwnProperty.call(models, model) ? models[model] : Object.prototype.hasOwnProperty.call(ownedModels,model) ? ownedModels[model] : [model, null, null];
    const identity=vehicleIdentity(model);
    const [existingName, brandKey, existingBrand] = entry;
    const name=identity.name??existingName;
    const brandName=existingBrand;
    const has = path => Boolean(assets && typeof assets.has === "function" && assets.has(path));
    const photoPath = `inventoryItems/vehicle/${model}.png`;
    const logoPath = brandKey && validBrand.test(brandKey) ? `vehicleBrands/${brandKey}.png` : null;
    const photo = has(photoPath) ? `cloud/${photoPath}` :
        legacyRentPhotos.has(model) ? `src/views/player/rentcar/assets/images/${model}.png` : null;
    return {model, name, isRL:identity.isRL, brandKey, brandName, logo: logoPath && has(logoPath) ? `cloud/${logoPath}` : null, photo};
}
