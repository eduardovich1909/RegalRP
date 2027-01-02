// The server sends JobsMinLvl as a JSON object keyed by the existing JobsId.
// This only presents the pre-existing level gate; the server still decides all
// employment, licences, active shifts and other restrictions on jobjoin.
export const JOB_IDS=Object.freeze([1,5,2,3,4,8,6,7]);
function nonnegativeInteger(raw){
    if(typeof raw==='string'&&/^\d+$/.test(raw))raw=Number(raw);
    return Number.isSafeInteger(raw)&&raw>=0?raw:null;
}
export function jobLevels(raw){
    if(typeof raw==='string'){try{raw=JSON.parse(raw);}catch{return {};}}
    if(!raw||typeof raw!=='object')return {};
    return Object.fromEntries(JOB_IDS.filter(id=>Object.hasOwn(raw,id)).map(id=>[id,nonnegativeInteger(raw[id])]));
}
export function jobState(levels,id,playerLevel,workId){
    const minimum=JOB_IDS.includes(id)&&Object.hasOwn(levels||{},id)?nonnegativeInteger(levels[id]):null;
    const level=nonnegativeInteger(playerLevel);
    const eligible=minimum!==null&&level!==null&&level>=minimum;
    const current=nonnegativeInteger(workId)===id;
    return {minimum,eligible,current,action:eligible?(current?-1:id):null};
}
