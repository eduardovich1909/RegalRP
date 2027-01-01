const int = (value,min,max) => Number.isSafeInteger(value)&&value>=min&&value<=max;
const limit=2147483647;
const text=(value,n)=>typeof value==='string'?value.trim().replace(/[\x00-\x1f\x7f]/g,'').slice(0,n):'';
export function normalizeFuelQuote(v){
    if(!v||typeof v!=='object'||!int(v.bizId,0,limit)||!int(v.maxFuel,1,500)||
        !int(v.fuel,0,v.maxFuel-1)||!int(v.unitPrice,1,limit)||!int(v.stock,1,limit)||
        !int(v.cash,0,Number.MAX_SAFE_INTEGER)||!int(v.governmentLiters,0,Math.min(v.stock,v.maxFuel-v.fuel))||
        ![v.x,v.y,v.z].every(Number.isFinite))return null;
    const free=v.maxFuel-v.fuel;
    const maxBuy=Math.min(free,v.stock,Math.floor(v.cash/v.unitPrice),Math.floor(limit/v.unitPrice));
    return {bizId:v.bizId,x:v.x,y:v.y,z:v.z,address:text(v.address,120),model:text(v.model,64),
        displayName:text(v.displayName,100),fuel:v.fuel,maxFuel:v.maxFuel,unitPrice:v.unitPrice,stock:v.stock,
        cash:v.cash,governmentLiters:v.governmentLiters,free,maxBuy,canFull:maxBuy===free};
}
export function fuelSelection(quote,amount){
    if(!quote||!int(amount,0,quote.maxBuy))return null;
    return {amount,total:amount*quote.unitPrice,after:quote.fuel+amount};
}
// Brand is display-only, matched by known real pump coordinates. Unknown or
// relocated stations intentionally use a neutral station icon instead of a
// fictitious brand. Coordinates from REGAL's base seed, names cross-checked
// with the location catalogue documented in docs/REGAL_FUEL_UI_20270101.md.
const brands=[
    [-70.15056,-1760.3136,'ltd','LTD Gasoline'],
    [172.451324,-1559.03955,'ron','RON'],
    [-319.5451,-1471.67883,'globe_oil','Globe Oil'],
    [-723.8925,-937.3113,'ltd','LTD Gasoline'],
    [1179.27014,-330.56427,'ltd','LTD Gasoline'],
    [2580.98145,361.828461,'ron','RON'],
    [2005.0813,3774.10132,'sandys',"Sandy’s Gas Station"],
    [-1798.73,802.12854,'ltd','LTD Gasoline'],
    [1700.30139,6417.06543,'globe_oil','Globe Oil'],
    [264.886475,-1258.879,'xero','Xero Gas'],
];
export function fuelStationBrand(q){
    const row=q&&brands.find(([x,y])=>Math.hypot(q.x-x,q.y-y)<=12);
    return row?{key:row[2],name:row[3]}:{key:null,name:'АЗС'};
}
