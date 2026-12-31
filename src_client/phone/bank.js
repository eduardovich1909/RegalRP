const {normalizeSenderId,systemSender,makePhoneEventCode}=require('../../shared/phone-integrity.cjs');
const active=()=>global.loggedin===true&&global.isPhoneOpen===true;
const validRequest=v=>typeof v==='string'&&/^[a-zA-Z0-9-]{1,64}$/.test(v);
const validToken=v=>typeof v==='string'&&/^[a-f0-9]{32}$/.test(v);
const personalNumber=v=>Number.isSafeInteger(v)&&normalizeSenderId(v)!==null&&!systemSender(v);
const amount=v=>Number.isSafeInteger(v)&&v>0&&v<=2147483647;
function parse(raw){
    if(typeof raw!=='string'||raw.length>4096)return null;
    try{const data=JSON.parse(raw);return data&&validRequest(data.request)?data:null;}catch{return null;}
}
gm.events.add('client.phone.bank.quote',(request,number,value)=>{
    if(!active()||!validRequest(request)||!personalNumber(number)||!amount(value))return;
    mp.events.callRemote('server.phone.bank.quote',request,number,value);
});
gm.events.add('client.phone.bank.confirm',(request,token,accepted)=>{
    if(!active()||!validRequest(request)||!validToken(token)||typeof accepted!=='boolean')return;
    mp.events.callRemote('server.phone.bank.confirm',request,token,accepted);
});
gm.events.add('client.phone.bank.quoteResult',raw=>{
    if(!active())return;
    const d=parse(raw);if(!d)return;
    const {request,code}=d;
    if(code==='ready'){
        if(!validToken(d.token)||!personalNumber(d.number)||typeof d.name!=='string'||!d.name.trim()||d.name.length>101||
            !amount(d.amount)||d.fee!==0||!Number.isSafeInteger(d.balance)||d.balance<d.amount||d.balance>2147483647)return;
        mp.gui.emmit(makePhoneEventCode('phoneBankQuote',{request,code,token:d.token,number:d.number,name:d.name,amount:d.amount,fee:d.fee,balance:d.balance}));
    }else if(['unavailable','invalid','cooldown','funds','recipient'].includes(code))
        mp.gui.emmit(makePhoneEventCode('phoneBankQuote',{request,code}));
});
gm.events.add('client.phone.bank.transferResult',raw=>{
    if(!active())return;
    const d=parse(raw);if(!d||!validToken(d.token)||!['committed','expired','unconfirmed'].includes(d.code))return;
    mp.gui.emmit(makePhoneEventCode('phoneBankTransfer',{request:d.request,token:d.token,code:d.code}));
});
