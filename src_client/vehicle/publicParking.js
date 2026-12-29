// The CEF receives catalogue data, not the server's one-use offer secrets.
let activeMenu=null;
const tokenPattern=/^[a-f0-9]{32}$/i;
const statuses=new Set(['available','stored','road','occupied','impound','pending','unavailable']);
const validId=n=>Number.isSafeInteger(n)&&n>0;
const close=(notifyServer=false)=>{
    if(!activeMenu)return;
    const token=activeMenu.token;
    activeMenu=null;
    if(notifyServer)mp.events.callRemote('server.publicParking.close',token);
    global.menuClose();
    mp.gui.emmit('window.router.setHud();');
};
gm.events.add('client.publicParking.open',raw=>{
    let data;
    try{data=JSON.parse(raw);}catch{return;}
    if(!data||typeof data.menu!=='string'||!tokenPattern.test(data.menu)||!validId(data.scope)||
        typeof data.site!=='string'||!Number.isSafeInteger(data.total)||data.total<1||
        !Number.isSafeInteger(data.free)||data.free<0||data.free>data.total||!Array.isArray(data.rows))return;
    if(global.menuCheck()&&!activeMenu){mp.events.callRemote('server.publicParking.close',data.menu);return;}
    const offers=new Map(),ids=new Set(),rows=[];
    for(const row of data.rows){
        if(!row||!validId(row.id)||ids.has(row.id)||typeof row.model!=='string'||typeof row.number!=='string'||!statuses.has(row.status))continue;
        ids.add(row.id);
        const price=validId(row.price)?row.price:null;
        const route=row.status==='road';
        const eligible=(route||data.free>0&&(row.status==='available'||row.status==='stored')&&price!==null)&&typeof row.token==='string'&&tokenPattern.test(row.token);
        if(eligible)offers.set(row.id,row.token);
        rows.push({id:row.id,model:row.model,number:row.number,status:row.status,reason:typeof row.reason==='string'?row.reason.slice(0,128):null,price,route,canDeliver:eligible});
    }
    const payload={menu:data.menu,scope:data.scope,site:data.site,free:data.free,total:data.total,safe:data.safe===true,rows};
    if(!activeMenu)global.menuOpen();
    activeMenu={token:data.menu,offers};
    mp.gui.emmit(`window.router.setView("PlayerPublicParking", ${JSON.stringify(payload)});`);
});
gm.events.add('client.publicParking.deliver',(menu,id)=>{
    if(!activeMenu||activeMenu.token!==menu||!validId(id))return;
    const row=activeMenu.offers.get(id);
    if(!row)return;
    // Server owns the exact single-use confirmation, not the browser.
    activeMenu.offers.clear();
    mp.events.callRemote('server.publicParking.deliver',menu,id,row);
});
gm.events.add('client.publicParking.exit',menu=>{if(activeMenu?.token===menu)close(true);});
gm.events.add('client.publicParking.close',menu=>{if(activeMenu?.token===menu)close(false);});
