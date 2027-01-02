const {buildCatalog,allowed}=require('../../shared/club-menu.cjs');
let active=null,sequence=0,lastAction=-Infinity;
global.openAlco=false;
const blocked=()=>!global.loggedin||global.chatActive||global.editing||global.cuffed||global.isDeath===true||global.isDemorgan===true||global.attachedtotrunk||global.isPhoneOpen||global.phoneCameraOpen||global.isNavigationOpen;
const send=js=>mp.gui.emmit(js);
function close(session=active?.session,release=true){
    if(!active||session!==active.session)return;
    const old=active;active=null;global.openAlco=false;
    send(`window.regalClubMenu.setOpen(false, ${old.session})`);
    // An overlay destroyed by another CEF view must not close that view's
    // menu. Explicit user close/character teardown releases this menu.
    if(release&&global.menuOpened)global.menuClose();
}
function project(club,owner,stock,prices,canSetPrice,itemIds){return buildCatalog(club,owner,stock,prices,canSetPrice,itemIds,translateText);}
function refresh(catalog){
    if(!active||catalog.club!==active.catalog.club)return;
    active.catalog=catalog;
    send(`window.regalClubMenu.setCatalog(${active.session}, ${JSON.stringify(catalog)})`);
}
gm.events.add('openAlco',(club,modifier,owner,stock,prices,canSetPrice,itemIds)=>{
    const catalog=project(club,owner,stock,prices,canSetPrice,itemIds);
    if(!catalog||blocked())return;
    if(active){if(active.catalog.club===club){refresh(catalog);return;}close();}
    if(global.menuCheck()||sequence>=Number.MAX_SAFE_INTEGER)return;
    const session=++sequence;active={session,catalog};lastAction=-Infinity;global.openAlco=true;
    global.menuOpen(true);gm.discord(translateText('Выбирает алкоголь в клубе'));
    send(`window.regalClubMenu.setOpen(true, ${session}, ${JSON.stringify(catalog)})`);
});
gm.events.add('client.club.update',(club,modifier,owner,stock,prices,canSetPrice,itemIds)=>{
    const catalog=project(club,owner,stock,prices,canSetPrice,itemIds);
    if(catalog&&active&&!blocked())refresh(catalog);
});
gm.events.add('client.club.close',(session,release=true)=>{
    if(Number.isSafeInteger(session)&&typeof release==='boolean')close(session,release);
});
gm.events.add('client.club.action',(session,action,index)=>{
    if(!active||session!==active.session||blocked()||!global.menuOpened||!allowed(active.catalog,action,index))return;
    const now=Date.now();if(now-lastAction<250)return;lastAction=now;
    // CEF never supplies club, price or a server command. We use exactly the
    // latest server-projected catalogue; the server independently rechecks it.
    const {catalog}=active;const expectedPrice=catalog.products[index].price;
    if(action===3)close(session);
    mp.events.callRemote('menu_alco',action,index,catalog.club,expectedPrice);
});
for(const event of ['toslots','client.character.selection.accepted'])gm.events.add(event,()=>close());
const inputKeys=[[172,'ArrowUp'],[173,'ArrowDown'],[174,'ArrowLeft'],[175,'ArrowRight'],[201,'Enter']];
function released(code){const c=mp.game.controls;return c.isDisabledControlJustReleased?.(0,code)||c.isControlJustReleased?.(0,code);}
gm.events.add('render',()=>{
    if(!active)return;
    if(blocked()||!global.menuOpened){close();return;}
    if(released(200)||released(177)){close();return;}
    // Controller/native fallback; CEF debounces against the same browser key.
    for(const [code,key] of inputKeys)if(released(code))send(`window.listernEvent('clubMenuKey', ${active.session}, ${JSON.stringify(key)})`);
});
