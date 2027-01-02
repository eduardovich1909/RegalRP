const {validActor,projectOnlineReward}=require('../../shared/online-reward.cjs');
let expected=null,confirmed=null,state=null,pending=null;
const actor=()=>validActor(global.regalUiActor)&&global.loggedin?global.regalUiActor:null;
function storedPin(uuid){
    try{return mp.storage.data.regalOnlineRewardPins?.[String(uuid)]!==false;}catch{return true;}
}
function publish(){
    const current=actor();
    const out=state&&confirmed===current&&state.uuid===current?{state,pinned:storedPin(current)}:null;
    mp.gui.emmit(`window.onlineRewardStore?.set(${JSON.stringify(JSON.stringify(out))})`);
}
function clear(next=null){
    expected=validActor(next)?next:null;confirmed=null;state=null;pending=null;
    publish();mp.gui.emmit("window.questStore?.reset()");
}
function accept(value){
    const current=actor();
    if(!current||value?.uuid!==current||expected!==null&&expected!==current)return false;
    const parsed=projectOnlineReward(value,current);
    if(!parsed)return false;
    confirmed=current;state=parsed;pending=null;publish();return true;
}
gm.events.add('client.character.selection.accepted',uuid=>clear(uuid));
gm.events.add('client.regal.profile.scope',uuid=>{if(uuid!==expected&&uuid!==confirmed)clear(uuid);});
gm.events.add('toslots',()=>clear());
gm.events.add('client.regal.onlineReward.state',raw=>{
    try{
        const data=JSON.parse(raw);
        if(data===null){state=null;pending=null;publish();return;}
        if(!accept(data)&&validActor(expected)&&data?.uuid===expected&&actor()===null){
            pending=projectOnlineReward(data,expected);
        }
    }catch{ /* Invalid packet must never create or advance displayed progress. */ }
});
gm.events.add('client.regal.onlineReward.read',publish);
gm.events.add('client.regal.onlineReward.pin',value=>{
    const current=actor();
    if(typeof value!=='boolean'||!current||confirmed!==current||state?.uuid!==current||
        !state.enabled||global.binderFunctions.CharacterMenuActive?.()!==true)return;
    try{
        if(typeof mp.storage.flush!=='function')throw Error('storage unavailable');
        const key=String(current),previous=mp.storage.data.regalOnlineRewardPins;
        const next={...(previous&&typeof previous==='object'&&!Array.isArray(previous)?previous:{})};
        next[key]=value;
        mp.storage.data.regalOnlineRewardPins=next;
        try{mp.storage.flush();}catch{mp.storage.data.regalOnlineRewardPins=previous;throw Error('storage');}
        publish();
    }catch{publish();}
});
gm.events.add(global.renderName['1s'],()=>{
    const current=actor();
    if(confirmed!==null&&confirmed!==current){clear();return;}
    if(pending&&current===pending.uuid)accept(pending);
});
