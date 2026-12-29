'use strict';
const definitions={
  112:['Полиция','police'],911:['Больница','ems'],333:['Механик','mech'],228:['Такси','taxi'],
  101:['REGAL RP','ra'],4386:['Банк','bank'],99999999:['Информатор','inform'],99999998:['Склад','sklad'],
  99999997:['Аукцион','auc'],99999996:['News','news'],99999995:['Арендатор','rent'],99999994:['Палатка','tent'],
  99999993:['Подсказки','help'],99999992:['Tinder','tinder'],99999991:['Прямой эфир','efir']
};
const normalizeSenderId=value=>{
  if(typeof value==='string' && !/^[1-9]\d{0,8}$/.test(value))return null;
  if(typeof value!=='string' && typeof value!=='number')return null;
  const n=Number(value);return Number.isSafeInteger(n)&&n>=1&&n<=999999999?n:null;
};
const systemSender=value=>{
  const id=normalizeSenderId(value),entry=id&&definitions[id];
  return entry?{Name:entry[0],Avatar:'cloud/contacts/'+entry[1]+'.svg',Number:id,IsSystem:true}:null;
};
const localAvatarPath=value=>typeof value==='string'&&/^cloud\/contacts\/[a-z0-9_-]+\.svg$/i.test(value)?value:null;
const phoneName=value=>typeof value==='string'&&value.trim()&&value.length<=16?value.trim():null;
const decodePhoneText=value=>typeof value==='string'?value.replace(/\$([1-8])\$/g,(_,n)=>['&','<','>','"',"'",'/','`','='][Number(n)-1]):'';
const escapePhoneText=value=>String(value).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[c]);
const literal=value=>JSON.stringify(value).replace(/[<>&\u2028\u2029]/g, c=>'\\u'+c.charCodeAt(0).toString(16).padStart(4,'0'));
const makePhoneEventCode=(name,...args)=>'window.listernEvent('+[name,...args].map(literal).join(',')+');';
module.exports={normalizeSenderId,systemSender,localAvatarPath,phoneName,decodePhoneText,escapePhoneText,makePhoneEventCode};
