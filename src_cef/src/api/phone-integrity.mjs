import integrity from '../../../shared/phone-integrity.cjs';
import emojis from '../views/player/hudevo/phonenew/components/messages/emoji/emojiList.json';
const {normalizeSenderId,systemSender,localAvatarPath,decodePhoneText,escapePhoneText}=integrity;
export function plainPhoneMessage(value){
    return decodePhoneText(value).replace(/:[a-zA-Z0-9_]+:/g,token=>typeof emojis[token]?.emoji==='string'?emojis[token].emoji:token);
}
export function htmlPhoneMessage(value){return escapePhoneText(plainPhoneMessage(value));}
export function normalizePhoneNotification(raw){
    try{
        const data=typeof raw==='string'?JSON.parse(raw):raw;
        if(!data||typeof data.Text!=='string')return false;
        const id=normalizeSenderId(data.Number);
        if(id===null)return false;
        const canonical=systemSender(id);
        const name=canonical?.Name||(typeof data.Name==='string'&&data.Name.trim()?data.Name.trim().slice(0,32):String(id));
        return {Number:id,Name:name,IsSystem:!!canonical,Avatar:canonical?.Avatar||localAvatarPath(data.Avatar),Text:plainPhoneMessage(data.Text.slice(0,1024)),ReceivedAt:Number.isFinite(data.ReceivedAt)?data.ReceivedAt:null};
    }catch{return false;}
}
