// Display-only allowlist. Exact installed addon model keys, not GTA brand resemblance.
// Names identify the model family, not inferred handling reference trims.
const names = Object.freeze({
  apriora:'LADA Priora', camry:'Toyota Camry', bmwm5:'BMW M5 F90',
  ferrari488:'Ferrari 488', bmwm3:'BMW M3', bmwm8:'BMW M8', bmwi8:'BMW i8',
  audirs7:'Audi RS 7', bmwx5:'BMW X5', bmwx6:'BMW X6 M', audir8:'Audi R8',
  ngtr:'Nissan GT-R', mbc63s:'Mercedes-AMG C 63 S', mbg63:'Mercedes-AMG G 63',
  mbamggt:'Mercedes-AMG GT', mb63gls:'Mercedes-AMG GLS 63',
  panamera:'Porsche Panamera', taycan:'Porsche Taycan', urus:'Lamborghini Urus',
  lambo580:'Lamborghini Huracán LP 580-2', sian:'Lamborghini Sián', gemera:'Koenigsegg Gemera',
  supra:'Toyota Supra', mazdarx7:'Mazda RX-7', '206gti':'Peugeot 206 GTi',
  auditt:'Audi TT', lexusgsf:'Lexus GS F', lx570:'Lexus LX 570', m750li:'BMW 750Li',
  brz13:'Subaru BRZ', subaruwrx:'Subaru WRX', mlevox:'Mitsubishi Lancer Evolution X',
  volvoxc90:'Volvo XC90', bmwe38:'BMW 7 Series E38', c7:'Chevrolet Corvette C7',
  c8:'Chevrolet Corvette C8', fordraptor:'Ford F-150 Raptor', jeepsrt8:'Jeep Grand Cherokee SRT',
  minic:'MINI Cooper', '16challenger':'Dodge Challenger', dodgecharger:'Dodge Charger',
  dodgeviper:'Dodge Viper', rrcullinan:'Rolls-Royce Cullinan', w223:'Mercedes-Benz S-Class W223',
  bentleyc:'Bentley Continental', db11:'Aston Martin DB11', bug300ss:'Bugatti Chiron Super Sport 300+',
  bug300ss2:'Bugatti Chiron Super Sport 300+', bugatti:'Bugatti Chiron', p1:'McLaren P1', monza:'Ferrari Monza',
  diablosv:'Lamborghini Diablo SV', lp700r:'Lamborghini Aventador Roadster',
  silvias15:'Nissan Silvia S15', markii:'Toyota Mark II', m3gtr:'BMW M3 GTR',
  teslas:'Tesla Model S', mbe420:'Mercedes-Benz E 420', fmustang95:'Ford Mustang',
  zagatosb:'Aston Martin Vanquish Zagato Shooting Brake', dawn:'Rolls-Royce Dawn',
  ftype:'Jaguar F-Type', rrsvr:'Range Rover Sport SVR', escalade900:'Cadillac Escalade',
  eldorado59:'Cadillac Eldorado', impala67:'Chevrolet Impala', ffastback66:'Ford Mustang Fastback',
  fxxkevo:'Ferrari FXX K Evo', g636x6:'Mercedes-Benz G 63 AMG 6x6',
});
// Explicit corrected GTA names, no RL.
const gtaNames=Object.freeze({corsita:'Lampadati Corsita',greenwood:'Bravado Greenwood',quad1:'Неизвестная модель',mysterycar:'Неизвестная модель',bvit:'Неизвестная модель',datsun:'Datsun (модель не подтверждена)',lambo640:'Lamborghini (модель не подтверждена)',lambo770:'Lamborghini (модель не подтверждена)',lambo770p:'Lamborghini (модель не подтверждена)'});
const keyOf = value => typeof value==='string'?value.trim().toLowerCase():'';
function realVehicleName(value) {
  const key=keyOf(value);
  return Object.prototype.hasOwnProperty.call(names,key)?names[key]:null;
}
function vehicleIdentity(value) {
  const key=keyOf(value), real=realVehicleName(key);
  return {model:key,name:real??(Object.prototype.hasOwnProperty.call(gtaNames,key)?gtaNames[key]:null),isRL:real!==null};
}
function vehicleDisplayText(value,fallback=value) {
  const identity=vehicleIdentity(value);
  return identity.name ? identity.name+(identity.isRL?' · RL':'') : fallback;
}
// Hash for native-only display contexts. Never use to change spawning or RPC values.
function joaat(value){
  let hash=0;
  for(const char of value){hash=(hash+char.charCodeAt(0))>>>0;hash=(hash+(hash<<10))>>>0;hash^=hash>>>6;}
  hash=(hash+(hash<<3))>>>0;hash^=hash>>>11;return (hash+(hash<<15))>>>0;
}
const byHash=new Map(Object.keys(names).map(key=>[joaat(key),key]));
function vehicleKeyFromHash(value){return Number.isInteger(value)?byHash.get(value>>>0)??null:null;}
module.exports={names,realVehicleName,vehicleIdentity,vehicleDisplayText,vehicleKeyFromHash};
