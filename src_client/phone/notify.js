const NotificationQueue=require('./notificationQueue.js');
const {normalizeSenderId,systemSender,localAvatarPath,makePhoneEventCode}=require('../../shared/phone-integrity.cjs');
const queue=new NotificationQueue(payload=>mp.gui.emmit(makePhoneEventCode('phone.notify',payload?JSON.stringify(payload):false)));
global.resetPhoneNotifications=()=>queue.reset();
let loggedIn=false;
gm.events.add(global.renderName["150ms"],()=>{
    if(!global.loggedin){if(loggedIn)queue.reset();loggedIn=false;return;}
    loggedIn=true;
    queue.tick(!global.menuOpened||global.isPhoneOpen);
});
gm.events.add('phone.notify',(number,msg,time)=>{
    const id=normalizeSenderId(number);
    if(!global.loggedin||id===null||typeof msg!=='string'||!msg.length)return;
    const contact=systemSender(id)||global.getContact(id)||{};
    queue.add({Number:id,Name:contact.Name||String(id),Avatar:localAvatarPath(contact.Avatar),Text:msg.slice(0,1024)},Number(time));
});
gm.events.add('client.phone.notify.ready',()=>{if(global.loggedin)queue.emit();});
