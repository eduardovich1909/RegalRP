// ATM //
var atmIndex = 0;
var atmTcheck = 0;
let ATMTemp = "";
let cashToken=null,pendingCashToken=null,cashActor=null;
const actor=()=>Number.isSafeInteger(global.regalUiActor)&&global.regalUiActor>0?global.regalUiActor:null;
const validToken=t=>typeof t==="string"&&/^[0-9a-f]{32}$/.test(t);
const balanceOf=v=>{
    if(typeof v==="string"&&!/^\d+$/.test(v)||typeof v!=="string"&&typeof v!=="number")return null;
    const n=Number(v);return Number.isSafeInteger(n)&&n>=0&&n<=2147483647?n:null;
};
function clearCash(){cashToken=null;pendingCashToken=null;cashActor=null;}
for(const event of ["client.character.selection.accepted","toslots","client:OnSelectCharacterv2","client:OnCreateCharacterv2"])gm.events.add(event,clearCash);

gm.events.add('openatm', () => {
    if (global.menuCheck()) return;
    global.menuOpen();
	gm.discord(translateText("Взаимодействует с банкоматом"));
});

gm.events.add('closeatm', () => {
    clearCash();
    global.menuClose();
    mp.gui.emmit(
        `window.router.setHud();`
    );
});

gm.events.add('setatm', (num,name,bal,sub,id,cash) => {
    const bank=balanceOf(bal),wallet=balanceOf(cash);
    // The old bridge dropped bal. Personal account snapshots carry exact
    // active character identity; business/house balances never update wallet.
    if(actor()!==null&&id===actor()&&/^\d+$/.test(String(num))&&Number(num)>0&&bank!==null&&wallet!==null)
        mp.gui.emmit(`window.charStore.charMoney(${wallet});window.charStore.charBankMoney(${bank});`);
    mp.gui.emmit(`window.router.setView("PlayerAtm", ${JSON.stringify({number:String(num),holder:String(name)})})`);
});

gm.events.add('atmCB', (type, data) => {
    clearCash();
    mp.events.callRemote('atmCB', type, data);
});

var LTPressed = 0;
gm.events.add('atmVal', (data,token) => {
    if(token!==undefined&&token!==null&&token!==""){
        const amount=balanceOf(data);
        if(!validToken(token)||token!==cashToken||cashActor===null||cashActor!==actor()||pendingCashToken!==null||amount===null||amount<=0)return;
        pendingCashToken=token;cashToken=null;
        mp.events.callRemote('atmVal',String(amount),token);
        return;
    }
    if(cashToken!==null||pendingCashToken!==null)return;

	try
	{
		if (new Date().getTime() - atmTcheck < 1000) {
			LTPressed++;
			if(LTPressed >= 10) {
				LTPressed = 0;
				mp.events.callRemote('atmDP');
			}
		} 
		else if(data === 0) {
			LTPressed = 0;
			mp.events.call('notify', 1, 9, translateText("Введите корректное значение."), 3000);
		}
		else {
			LTPressed = 0;
			mp.events.callRemote('atmVal', data);
			atmTcheck = new Date().getTime();
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "player/atm", "atmVal", e.toString());
	}
});

gm.events.add('atmOpen', (data) => {
    clearCash();
    try{
        const parsed=JSON.parse(data);
        if(Array.isArray(parsed)&&parsed[0]===2&&validToken(parsed[3])&&actor()!==null){cashToken=parsed[3];cashActor=actor();}
    }catch{} // Existing noncash routes use JS-array strings.
    mp.gui.emmit(`window.atm.open(${data})`);
});

gm.events.add('atmCashResult',(token,status,amount,cash,bank,id)=>{
    if(!validToken(token)||token!==pendingCashToken||cashActor!==actor()||id!==cashActor||
        !["committed","rejected","uncertain"].includes(status))return;
    if(status==="committed"){
        amount=balanceOf(amount);cash=balanceOf(cash);bank=balanceOf(bank);
        if(amount===null||amount<=0||cash===null||bank===null)return;
    }
    pendingCashToken=null;
    const result={token,status,amount:status==="committed"?amount:0,cash:status==="committed"?cash:null,bank:status==="committed"?bank:null};
    const projection=status==="committed"?`window.charStore.charMoney(${cash});window.charStore.charBankMoney(${bank});`:"";
    mp.gui.emmit(`${projection}window.atm.cashResult(${JSON.stringify(result)})`);
});

gm.events.add('atmOpenBiz', (data1, data2) => {
    clearCash();
    mp.gui.emmit(`window.atm.open([3, ${data1}, ${data2}])`);
});

gm.events.add('atm', (index, data) => 
{
	try
	{
		if (index == 4) {
			ATMTemp = data;
			//mp.gui.emmit('window.atm.change(44)');
		}
		else if (index == 44) {
			mp.events.callRemote('atm', 4, data, ATMTemp);
			mp.gui.emmit('window.atm.reset()');
			return;
		}
		else if (index == 33) {
			mp.events.callRemote('atm', 3, data, ATMTemp);
		}
		else {
			mp.events.callRemote('atm', index, data);
			mp.gui.emmit('window.atm.reset()');
		}
	}
	catch (e) 
	{
		mp.events.callRemote("client_trycatch", "player/atm", "atm", e.toString());
	}
});