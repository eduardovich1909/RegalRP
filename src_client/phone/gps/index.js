const
    clientName = "client.phone.gps.",
    rpcName = "rpc.phone.gps.",
    serverName = "server.phone.gps.";

let routes=[],routesToName=new Map(),catalogState="loading",revision=0,requestCounter=0,pendingRequest=null;
let activeRows=new Map(),legacySub=null,pendingNamedRoute=null,pendingTimer=null;
const FRESH_MS=15000,REFRESH_MS=10000,RETRY_MS=5000;
let characterActive=false,lastSuccess=0,lastAttempt=-Infinity,lastRaw=null;
let readyAttempt=null,prewarmSeen=false,earlyReadyError=false,prewarmRetryUsed=false;
function fresh(){return characterActive&&catalogState==="ready"&&Date.now()-lastSuccess<FRESH_MS;}
const stopTimer=()=>{if(pendingTimer!==null&&typeof clearTimeout==="function")clearTimeout(pendingTimer);pendingTimer=null;};
const publish=()=>{if(mp.gui&&typeof mp.gui.emmit==="function")mp.gui.emmit("window.listernEvent('phoneGpsLoad')");};
const finite=n=>typeof n==="number"&&Number.isFinite(n)&&Math.abs(n)<=1000000;
const validId=n=>Number.isSafeInteger(n)&&n>=0;
const nameKey=s=>typeof s==="string"?s.trim().toLocaleLowerCase():"";
const validName=s=>typeof s==="string"&&s.trim().length>0&&s.length<=160;
const posArray=raw=>Array.isArray(raw)&&finite(raw[0])&&finite(raw[1])?{x:raw[0],y:raw[1],z:0}:null;
const currentPosition=()=>{
    try{const p=mp.players.local.position;return p&&finite(p.x)&&finite(p.y)&&finite(p.z)?{x:p.x,y:p.y,z:p.z}:null;}catch{return null;}
};
const distance=(a,b)=>a&&b?Math.round(Math.hypot(a.x-b.x,a.y-b.y)):null;
const nearest=(points,from)=>{
    if(!from||!points?.length)return null;
    return points.reduce((best,p)=>!best||Math.hypot(p.pos.x-from.x,p.pos.y-from.y)<Math.hypot(best.pos.x-from.x,best.pos.y-from.y)?p:best,null);
};
function clear(state){
    routes=[];routesToName=new Map();activeRows=new Map();legacySub=null;catalogState=state;revision++;
}
function parse(raw){
    const data=JSON.parse(raw);
    if(!Array.isArray(data))throw new Error("GPS catalogue is not an array");
    const result=[];
    for(const category of data){
        if(!Array.isArray(category)||!validName(category[0])||!Array.isArray(category[2]))continue;
        const name=category[0],icon=typeof category[1]==="string"&&/^[a-z0-9_-]+$/i.test(category[1])?category[1]:"recent";
        const content=[];
        for(const entry of category[2]){
            if(!Array.isArray(entry)||!validName(entry[0])||!Array.isArray(entry[1]))continue;
            const item={name:entry[0],description:validName(entry[2])?entry[2]:null,points:[],group:false};
            const direct=posArray(entry[1]);
            if(direct)item.points.push({pos:direct,label:null});
            else {
                item.group=true;
                for(const point of entry[1]){
                    const pos=posArray(point);if(!pos)continue;
                    const label=typeof point[2]==="number"&&Number.isFinite(point[2])?String(point[2]):validName(point[2])?point[2]:null;
                    item.points.push({pos,label});
                }
            }
            if(item.points.length)content.push(item);
        }
        if(content.length)result.push({name,icon,content});
    }
    return result;
}
gm.events.add(clientName+"init",(json,request)=>{
    // A reply must belong to the exact in-flight request for this spawn.
    // Untagged phone-open replies can outlive a slot switch.
    if(!characterActive||pendingRequest===null||request!==pendingRequest)return;
    pendingRequest=null;stopTimer();
    const requestedName=pendingNamedRoute;pendingNamedRoute=null;
    try{
        if(catalogState==="ready"&&json===lastRaw){
            lastSuccess=Date.now();publish();if(requestedName)resolveNamedRoute(requestedName);return;
        }
        const parsed=parse(json);
        clear("loading");routes=parsed;lastRaw=json;
        for(const route of routes)for(const item of route.content){
            const key=nameKey(item.name),existing=routesToName.get(key)||[];
            existing.push(...item.points);routesToName.set(key,existing);
        }
        catalogState="ready";lastSuccess=Date.now();
    }catch{clear("error");}
    publish();
    if(requestedName)resolveNamedRoute(requestedName);
});
function requestCatalog(routeName=null,background=false){
    if(!characterActive)return;
    if(pendingRequest!==null){
        if(routeName!==null)pendingNamedRoute=routeName;
        return;
    }
    pendingRequest=++requestCounter;pendingNamedRoute=routeName;lastAttempt=Date.now();
    // Refresh a visible catalogue without blanking it. Confirmation below
    // refuses a stale revision and the response replaces it atomically.
    if(!background||catalogState!=="ready"){clear("loading");publish();}
    stopTimer();const token=pendingRequest;
    if(typeof setTimeout==="function")pendingTimer=setTimeout(()=>{
        if(token!==pendingRequest)return;
        const requestedName=pendingNamedRoute;pendingRequest=null;pendingNamedRoute=null;pendingTimer=null;
        clear("error");publish();if(requestedName)resolveNamedRoute(requestedName);
    },8000);
    mp.events.callRemote(serverName+"refresh",pendingRequest);
}
gm.events.add(clientName+"refresh",()=>requestCatalog(null,true));
function resetCatalog(){
    characterActive=false;pendingRequest=null;pendingNamedRoute=null;stopTimer();
    lastSuccess=0;lastAttempt=-Infinity;lastRaw=null;
    readyAttempt=null;prewarmSeen=false;earlyReadyError=false;prewarmRetryUsed=false;clear("loading");publish();
}
gm.events.add("toslots",resetCatalog);
gm.events.add("client.character.selection.accepted",resetCatalog);
gm.events.add("ready",()=>{
    if(characterActive)return;
    characterActive=true;readyAttempt=requestCounter+1;requestCatalog(null,true);
});
// The original ready event remains a compatible fallback. A dedicated
// actor-scoped signal follows the server's IsSpawned=true write. If the
// first fallback was denied before that write, allow one immediate retry.
gm.events.add("client.regal.ui.prewarm",actor=>{
    if(!characterActive||!validId(actor)||actor===0||global.regalUiActor!==actor||prewarmSeen)return;
    prewarmSeen=true;
    if(earlyReadyError&&pendingRequest===null&&catalogState==="error"&&requestCounter===readyAttempt&&!prewarmRetryUsed){
        prewarmRetryUsed=true;requestCatalog(null,true);
    }
});
global.navigationCatalogAllowed=()=>characterActive;
global.navigationPrefetch=()=>{
    if(!characterActive||pendingRequest!==null)return;
    if(catalogState==="error"&&Date.now()-lastAttempt<RETRY_MS)return;
    if(catalogState!=="ready"||Date.now()-lastSuccess>=REFRESH_MS)requestCatalog(null,true);
};
gm.events.add("render",()=>{if(characterActive&&global.loggedin)global.navigationPrefetch();});
gm.events.add(clientName+"error",request=>{
    if(request!==pendingRequest)return;
    const requestedName=pendingNamedRoute;
    pendingRequest=null;pendingNamedRoute=null;stopTimer();
    if(request===readyAttempt){
        earlyReadyError=true;
        if(prewarmSeen&&!prewarmRetryUsed){prewarmRetryUsed=true;requestCatalog(requestedName,true);return;}
    }
    clear("error");publish();
    if(requestedName)resolveNamedRoute(requestedName);
});

function selectPoint(item,from){
    if(!item?.points?.length)return null;
    return item.group?nearest(item.points,from):item.points[0];
}
function waypoint(point){
    if(!point||!finite(point.x)||!finite(point.y))return false;
    mp.events.call("createWaypoint",point.x,point.y);return true;
}
function resolveNamedRoute(name){
    const candidates=fresh()?routesToName.get(nameKey(name)):null;
    const point=candidates?.length===1?candidates[0]:nearest(candidates,currentPosition());
    if(!point||!waypoint(point.pos))mp.events.call("notify",4,9,"Точка назначения недоступна",2500);
}
gm.events.add("gps.name",name=>{
    // The Auto Plus empty-state action closes the phone immediately. Resolve
    // this public rental shortcut only against a fresh server projection so a
    // disabled/deleted rental NPC cannot remain the destination.
    if(nameKey(name)===nameKey("Ближайшая аренда транспорта")||!fresh())requestCatalog(name);
    else resolveNamedRoute(name);
});

// New catalogue API: the CEF can preview/search exact coordinates, but it
// confirms only an opaque current revision/key. The client resolves the
// same selected eligible row and never accepts arbitrary coordinates here.
function catalogSnapshot(){
    const position=currentPosition();
    const categories=[],rows=[];
    activeRows=new Map();
    if(characterActive&&catalogState==="ready")routes.forEach((route,c)=>{
        categories.push({id:c,name:route.name,icon:route.icon});
        route.content.forEach((item,i)=>{
            const named=item.group&&item.points.some(p=>p.label!==null);
            const add=(point,p,name,kind)=>{
                if(!point)return;
                const key=c+":"+i+":"+p;
                const row={key,category:c,categoryName:route.name,icon:route.icon,name,pos:point.pos,dist:distance(point.pos,position),description:item.description,kind};
                activeRows.set(key,point.pos);rows.push(row);
            };
            if(named)item.points.forEach((point,p)=>add(point,p,item.name+(point.label!==null?" #"+point.label:""),"point"));
            else {const chosen=selectPoint(item,position);add(chosen,item.points.indexOf(chosen),item.name,item.group?"nearest":"point");}
        });
    });
    return {state:catalogState,revision,position,categories,rows};
}
rpc.register(rpcName+"catalog",()=>JSON.stringify(catalogSnapshot()));
global.navigationCatalogForOpen=()=>{
    if(!characterActive)return null;
    if(fresh()||catalogState==="error")return catalogSnapshot();
    global.navigationPrefetch();return null;
};
function confirmRoute(selection){
    if(!fresh()||selection?.revision!==revision||typeof selection.key!=="string")return JSON.stringify({ok:false});
    return JSON.stringify({ok:waypoint(activeRows.get(selection.key))});
}
rpc.register(rpcName+"setRoute",confirmRoute);
// Standalone F3 only accepts a route from the currently open panel session.
rpc.register("rpc.navigation.setRoute",selection=>{
    if(!global.isNavigationOpen||selection?.session!==global.navigationSession)return JSON.stringify({ok:false});
    return confirmRoute(selection);
});

// Keep legacy RPC contracts for existing screens/help and regression tests;
// the old global subcategory cursor is now bound to its exact revision and
// category, and every index is checked.
const routeAt=index=>validId(index)?routes[index]:null;
const itemAt=(route,id)=>route&&validId(id)?route.content[id]:null;
const blank=()=>({name:"",icon:"recent",content:[]});
rpc.register(rpcName+"getRoutes",()=>JSON.stringify(routes.map(({name,icon})=>({name,icon}))));
rpc.register(rpcName+"getList",index=>{
    legacySub=null;
    const route=routeAt(index),from=currentPosition();
    if(!route)return JSON.stringify(blank());
    return JSON.stringify({name:route.name,icon:route.icon,content:route.content.map(item=>{
        const point=selectPoint(item,from);
        return {name:item.name,pos:point?.pos??null,isSub:item.group&&item.points.some(p=>p.label!==null),dist:distance(point?.pos,from)};
    })});
});
rpc.register(rpcName+"getSubList",selection=>{
    legacySub=null;
    const route=routeAt(selection?.index),item=itemAt(route,selection?.id),from=currentPosition();
    if(!item||!item.group||!item.points.some(p=>p.label!==null))return JSON.stringify(blank());
    legacySub={revision,index:selection.index,id:selection.id};
    return JSON.stringify({name:route.name,icon:route.icon,content:item.points.map(point=>({
        name:item.name+(point.label!==null?" #"+point.label:""),pos:point.pos,dist:distance(point.pos,from)
    }))});
});
rpc.register(rpcName+"getItem",selection=>{
    const route=routeAt(selection?.index),from=currentPosition();
    if(!route)return JSON.stringify({});
    if(legacySub&&(legacySub.revision!==revision||legacySub.index!==selection.index))legacySub=null;
    const sub=legacySub!==null;
    const item=itemAt(route,sub?legacySub.id:selection?.id);
    if(!item)return JSON.stringify({});
    if(sub&&!validId(selection.id))return JSON.stringify({});
    const point=sub?item.points[selection.id]:selectPoint(item,from);
    if(!point)return JSON.stringify({});
    return JSON.stringify({name:item.name+(sub&&point.label!==null?" #"+point.label:""),icon:route.icon,pos:point.pos,dist:distance(point.pos,from)});
});

Natives.SET_WAYPOINT_OFF = () => mp.game.invoke('0xA7E4E2D361C2627F');

// Own resources, not the shared checkpoint ID array, player waypoint or global GPS.
let schoolRoute = null;
const clearSchoolRoute = token => {
    if (!schoolRoute || schoolRoute.token !== token) return;
    const route = schoolRoute;
    schoolRoute = null;
    try { if (route.marker) route.marker.destroy(); }
    catch (e) { mp.events.callRemote("client_trycatch", "phone/gps", "drivingSchool.marker", e.toString()); }
    if (route.blip) {
        try { route.blip.setRoute(false); }
        catch (e) { mp.events.callRemote("client_trycatch", "phone/gps", "drivingSchool.blipRoute", e.toString()); }
        try { route.blip.destroy(); }
        catch (e) { mp.events.callRemote("client_trycatch", "phone/gps", "drivingSchool.blip", e.toString()); }
    }
};
gm.events.add("client.drivingSchool.route", (token, x, y, z) => {
    if (typeof token !== "string" || ![x, y, z].every(Number.isFinite)) return;
    if (schoolRoute) clearSchoolRoute(schoolRoute.token);
    schoolRoute = { token, marker: null, blip: null };
    try {
        schoolRoute.marker = mp.markers.new(1, new mp.Vector3(x, y, z - 0.8), 8, {
            visible: true, dimension: 0, color: [30, 210, 80, 255]
        });
        schoolRoute.blip = mp.blips.new(162, new mp.Vector3(x, y, z), {
            name: "Автошкола", color: 2, shortRange: false
        });
        schoolRoute.blip.setRoute(true);
        schoolRoute.blip.setRouteColour(2);
    } catch (e) {
        clearSchoolRoute(token);
        mp.events.callRemote("client_trycatch", "phone/gps", "drivingSchool.route", e.toString());
    }
});
gm.events.add("client.drivingSchool.clear", clearSchoolRoute);

gm.events.add("gps.setPoint", (json) => {
    json = JSON.parse(json);

    mp.events.call("gps.clearPoint");

    Natives.SET_WAYPOINT_OFF ();

    global.gps = mp.blips.new(162, new mp.Vector3(json.x, json.y, 0), {
        'name': json.name,
        'color': 5,
        'shortRange': false
    });
    global.gps.setRoute(true);
    global.gps.setRouteColour(5);

    mp.game.audio.setGpsActive(true);

    //mp["events"]["callRemote"]("gps.server.setPoint", JSON["stringify"](json))
})

gm.events.add("gps.clearPoint", () => {

    if (global.gps) {
        global.gps.setRoute(false);
        global.gps.destroy();
    }
    global.gps = null;
})

gm.events.add("gps.pointDefault", (name) => {

    mp.events.callRemote("gps.pointDefault", name);
})

