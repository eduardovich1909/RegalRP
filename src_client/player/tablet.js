// A standalone, session-bound surface using the existing property domain.
let active=null,sequence=0;
global.isTabletOpen=false;global.tabletSession=0;global.tabletLocalModal=false;global.tabletDialogOpen=false;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const blocked=()=>!global.loggedin||actor()===null||global.chatActive||global.editing||global.cuffed||global.isDeath===true||global.isDemorgan===true||global.attachedtotrunk||global.phoneCameraOpen||global.isPhoneOpen||global.isNavigationOpen||global.openAlco;
const valid=session=>!!active&&active.session===session&&active.actor===actor()&&!blocked()&&global.menuOpened;
const actions=new Set(['loadProperty','cancelProperty','house.load','house.close','house.action','house.openPark','house.fUse','house.fBuy','house.rAccess','house.rDell','business.load','business.close','business.loadStats','business.extraCharge','business.addOrder','business.cancelOrder','business.maxProducts','business.sell']);
const reads=new Set(['propertyCatalog','house.snapshot','house.getStats','house.houseData','house.houseFurnitures','house.residentsData','house.garagesData','business.getStats','business.getProducts','business.getProduct','business.getType','business.getOrders','business.getOrder']);
function close(session=active?.session,release=true){
    if(!active||active.session!==session)return false;
    active=null;global.isTabletOpen=false;global.tabletLocalModal=false;global.tabletDialogOpen=false;
    for(const name of ['house.close','business.close','property.close'])mp.events.call('client.phone.'+name);
    mp.gui.emmit(`window.regalTablet.setOpen(false, ${session})`);
    if(release&&global.menuOpened)global.menuClose();
    return true;
}
global.closeTablet=()=>close();
global.binderFunctions.openTablet=()=>{
    if(active)return global.tabletLocalModal||global.tabletDialogOpen?false:close();
    if(blocked()||global.menuCheck()||sequence>=2147483647)return false;
    const session=++sequence;active={session,actor:actor()};global.tabletSession=session;global.isTabletOpen=true;
    global.menuOpen(true);
    mp.gui.emmit(`window.regalTablet.setOpen(true, ${session}, ${active.actor})`);
    return true;
};
gm.events.add('client.tablet.close',(session,release=true)=>{if(Number.isSafeInteger(session)&&typeof release==='boolean'&&(!release||!global.tabletDialogOpen&&!global.tabletLocalModal))close(session,release);});
// The family overview is read-only. Management continues through the established guarded menu.
gm.events.add('client.tablet.family.load',(session,request)=>{
    if(!valid(session)||global.tabletDialogOpen||!Number.isSafeInteger(request)||request<=0||request>2147483647||request<=(active.familyRequest||0))return;
    active.familyRequest=request;active.familyId=null;
    mp.events.callRemote('server.tablet.family.load',session,request);
});
gm.events.add('client.tablet.family.result',(session,request,scope,orgId,payload)=>{
    if(!valid(session)||active.familyRequest!==request||active.actor!==scope||!Number.isSafeInteger(orgId)||orgId< -1||typeof payload!=='string')return;
    if(orgId>=0&&orgId!==Number(global.organizationId||0))return;
    try{const data=JSON.parse(payload);if(orgId>0&&(!data||data.id!==orgId||!Array.isArray(data.members)))return;if(orgId<=0&&data!==null)return;}catch{return;}
    active.familyId=orgId>0?orgId:null;
    mp.gui.emmit(`window.listernEvent('regal.tablet.family',${session},${request},${scope},${orgId},${JSON.stringify(payload)})`);
});
gm.events.add('client.tablet.family.manage',(session,id)=>{
    if(!valid(session)||global.tabletDialogOpen||global.tabletLocalModal||!Number.isSafeInteger(id)||id<=0||active.familyId!==id||Number(global.organizationId)!==id)return;
    if(typeof global.binderFunctions.CharacterMenuOpen==='function'&&close(session))global.binderFunctions.CharacterMenuOpen('Organization');
});
gm.events.add('client.tablet.property.action',(session,name,...args)=>{
    if(!valid(session)||!actions.has(name)||global.tabletDialogOpen)return;
    mp.events.call('client.phone.'+name,...args);
});
gm.events.add('client.tablet.property.modal',(session,open)=>{if(valid(session)&&typeof open==='boolean')global.tabletLocalModal=open;});
gm.events.add('client.tablet.property.inputFocus',(session,focused)=>{if(valid(session)&&typeof focused==='boolean')global.menuOpen(!focused);});
const detail=(kind)=>{try{return JSON.parse(global.regalPropertyReads?.[kind==='house'?'house.houseData':'business.getStats']?.()||'null');}catch{return null;}};
const exactDetail=(kind,id)=>{const d=detail(kind);return Number.isSafeInteger(id)&&id>=0&&d?.id===id&&d?.scope===actor();};
gm.events.add('client.tablet.property.gps',(session,name,id)=>{
    if(!valid(session)||global.tabletDialogOpen)return;
    if(name==='house'||name==='biz'){
        if(!exactDetail(name,id))return;
        mp.events.callRemote('server.tablet.property.waypoint',name,id);
    }else if(name==='Мебельный магазин'){
        const d=detail('house');if(!d||!exactDetail('house',d.id))return;
        mp.events.call('gps.name',name);
    }else return;
    close(session);
});
gm.events.add('client.tablet.property.taxi',session=>{
    if(!valid(session)||global.tabletDialogOpen)return;
    const d=detail('house');if(!d||!exactDetail('house',d.id))return;
    if(close(session))mp.events.call('client.phone.open','taxi');
});
rpc.register('rpc.tablet.property.read',payload=>{
    if(!Array.isArray(payload))return null;
    const [session,name,...args]=payload;
    if(!valid(session)||!reads.has(name))return null;
    return global.regalPropertyReads?.[name]?.(...args)??null;
});
for(const event of ['toslots','client.character.selection.accepted','client:OnSelectCharacterv2','client:OnCreateCharacterv2'])gm.events.add(event,()=>close());
gm.events.add('render',()=>{
    if(!active)return;
    if(!valid(active.session)){close(active.session,global.menuOpened&&!global.isPopup);return;}
    if(!global.isPopup&&!global.tabletLocalModal&&!global.tabletDialogOpen&&(mp.game.controls?.isDisabledControlJustReleased?.(0,200)||mp.game.controls?.isDisabledControlJustReleased?.(0,177)))close();
});
