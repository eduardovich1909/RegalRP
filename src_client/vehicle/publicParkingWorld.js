// Display-only terrain snapping. The server independently checks its configured booth position.
let sites=[], loaded=false, lastRequest=0, ownPrompt=false;
const label='PublicParkingService';
const near=(p,s)=>Math.hypot(p.x-s.x,p.y-s.y)<=2&&Math.abs(p.z-s.z)<=1.5;
const local=()=>global.loggedin&&global.localplayer&&global.localplayer.dimension===0?global.localplayer:null;
global.regalPublicParkingNearby=()=>{
    const player=local();
    return !!(player&&!player.vehicle&&sites.some(s=>near(player.position,s)));
};
gm.events.add('client.publicParking.sites',raw=>{
    let rows;try{rows=JSON.parse(raw);}catch{return;}
    if(!Array.isArray(rows)||rows.length>32)return;
    sites=rows.filter(s=>s&&Number.isSafeInteger(s.id)&&s.id>0&&[s.x,s.y,s.z].every(n=>Number.isFinite(n)&&Math.abs(n)<1000000)).map(s=>({...s,ground:null,nextGround:0}));loaded=true;
});
function ground(s,now){
    if(now<s.nextGround)return s.ground;
    s.nextGround=now+1000;
    let z=null;
    try{
        const data=mp.game.gameplay.getGroundZAndNormalFor3DCoord(s.x,s.y,s.z+1);
        if(data&&data.result===true)z=data.groundZ;
    }catch{}
    if(z===null)try{z=mp.game.gameplay.getGroundZFor3dCoord(s.x,s.y,s.z+1,0,false);}catch{}
    if(Number.isFinite(z)&&z>=s.z-3&&z<=s.z+.25)s.ground=z;
    return s.ground;
}
gm.events.add('render',()=>{
    if(!global.loggedin){loaded=false;sites=[];lastRequest=0;ownPrompt=false;return;}
    const now=Date.now();
    if(!loaded&&now-lastRequest>=3000){lastRequest=now;mp.events.callRemote('server.publicParking.sites');}
    const player=local();
    const nearby=global.regalPublicParkingNearby();
    if(ownPrompt&&(!nearby||global.isEnter!==label)){
        if(global.isEnter===label)mp.events.call('hud.cEnter');ownPrompt=false;
    }
    if(nearby&&!global.isEnter){ownPrompt=true;mp.events.call('hud.oEnter',label);}
    if(!player)return;
    for(const s of sites){
        if(Math.hypot(player.position.x-s.x,player.position.y-s.y)>70||Math.abs(player.position.z-s.z)>12)continue;
        const z=ground(s,now);
        // Do not guess the terrain if collision has not streamed yet.
        if(z===null)continue;
        mp.game.graphics.drawMarker(1,s.x,s.y,z,0,0,0,0,0,0,1.05,1.05,.8,0,155,220,130,false,false,2,false,null,null,false);
    }
});
