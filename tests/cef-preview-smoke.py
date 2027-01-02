# Run after building CEF and starting npm run preview (localhost).
# Requires Python Playwright and a locally installed Chromium-compatible browser.
import os
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage'])
 page=browser.new_page(viewport={'width':1920,'height':1080})
 errors=[]
 page.on('pageerror', lambda e: errors.append(str(e)))
 page.route('**/*',lambda route: route.continue_() if route.request.url.startswith('http://127.0.0.1:8888/') or route.request.url.startswith('data:') else route.abort())
 page.add_init_script("""window.name="regal-preview"; window.__regalCalls=[];window.__gpsSelections=[];window.__gpsWaypoints=[];
 window.__gpsCatalog={state:"ready",revision:12,position:{x:120.0,y:-940.0,z:0},
 categories:[{id:0,name:"Важное",icon:"recent"},{id:1,name:"Аренда транспорта",icon:"recent"}],
 rows:[{key:"0:0:0",category:0,categoryName:"Важное",name:"Автошкола",pos:{x:435.8382,y:-984.11847,z:0},dist:320},
 {key:"1:0:0",category:1,categoryName:"Аренда транспорта",name:"Аренда транспорта",pos:{x:150,y:-940,z:0},dist:30}]};
 window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
  window.__regalCalls.push(args);
  if(args[0]==="client.phone.gps.refresh")setTimeout(()=>window.listernEvent("phoneGpsLoad"),5);
  if(args[0]!=="__rpc:process")return;
  const req=JSON.parse(args[1]);
  if(!req.req)return;
  const mock={
   "rpc.phone.isCall":false,
   "rpc.phone.getRecents":JSON.stringify([{Name:"Preview Contact",Number:123456,isCall:true,time:0}]),
   "rpc.phone.getContact":JSON.stringify({Name:"Preview Contact",Number:123456,IsSystem:false,IsAdded:false,IsBlackList:false}),
   "rpc.phone.settings.wallpaper":"",
   "rpc.phone.settings.isAir":false,
   "rpc.phone.settings.forbesVisible":false,
   "rpc.phone.gps.catalog":JSON.stringify(window.__gpsCatalog),
   "rpc.getStreetName":"Демо-улица",
   "rpc.getAreaName":"Демонстрационный район"
  };
  // Reflect the real client contract: resolve the current catalogue revision and
  // exact row key, never CEF-supplied arbitrary coordinates.
  if(req.name==="rpc.navigation.setRoute"){
   window.__gpsSelections.push(req.args);
   const row=req.args?.revision===window.__gpsCatalog.revision &&
      req.args.session===1 && Object.keys(req.args).sort().join(",")==="key,revision,session" ?
      window.__gpsCatalog.rows.find(row=>row.key===req.args.key):null;
   if(row)window.__gpsWaypoints.push(row.pos);
   mock[req.name]=JSON.stringify({ok:!!row});
  }
  if(Object.hasOwn(mock,req.name))setTimeout(()=>window["__rpc:process"](JSON.stringify({ret:1,id:req.id,env:"client",res:mock[req.name]})),0);
 },invoke:()=>{}};""")
 page.goto('http://127.0.0.1:8888/',wait_until='domcontentloaded',timeout=60000)
 page.wait_for_timeout(2000)
 print('page errors:',errors[:10])
 print('router',page.evaluate("typeof window.router"),'auth',page.locator('#newauthentication').count(),'buttons',page.locator('button').count())
 if page.evaluate('typeof window.router')!='object': raise RuntimeError('router did not initialize')
 page.evaluate("window.FadeScreen(false, 0); window.accountStore.accountLogin('preview_user'); window.router.setView('PlayerAuthentication')")
 page.get_by_role('button',name='Новости',exact=True).wait_for(timeout=10000)
 # Actual cinematic entry and its keyboard navigation must not submit login.
 nav=page.get_by_role('button',name='Новости',exact=True)
 nav.focus();page.keyboard.press('Space');page.get_by_role('button',name='В меню',exact=True).wait_for()
 back=page.get_by_role('button',name='В меню',exact=True)
 back.focus();page.keyboard.press('Enter');page.get_by_role('button',name='Войти в игру',exact=True).wait_for()
 welcome=page.get_by_role('button',name='Войти в игру',exact=True);welcome.focus();page.keyboard.press('Enter')
 page.get_by_role('heading',name='АВТОРИЗАЦИЯ').wait_for(timeout=10000)
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client:OnSignInv2').length")==0,'opening login submitted credentials'
 print('PASS keyboard news, welcome and explicit authentication navigation')
 print('visible inputs:',page.locator('#newauthentication input').count())
 page.locator('#newauthentication input').nth(0).fill('preview_user')
 page.locator('#newauthentication input').nth(1).fill('Test12345678')
 page.locator('#newauthentication input').nth(1).press('Enter')
 page.wait_for_timeout(200)
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client:OnSignInv2').length")==1,'login submission'
 print('PASS enter dispatches exactly one login')
 page.locator('.regal-auth-form').get_by_role('button',name='Забыли пароль?',exact=True).click()
 page.wait_for_timeout(200)
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client:OnSignInv2').length")==1,'restore submitted login'
 print('PASS restore navigation does not submit login')
 page.get_by_label('Логин',exact=True).fill('preview_user')
 page.locator('#newauthentication form button[type=submit]').click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='restorepass'&&x[1]===0&&x[2]==='preview_user')")
 page.evaluate("window.events.callEvent('cef.authentication.restoreStep',1)")
 page.locator('.regal-auth-form').get_by_label('Код из письма',exact=True).fill('12345678')
 page.get_by_label('Новый пароль',exact=True).fill('NewSecret12345')
 page.get_by_label('Повторите пароль',exact=True).fill('NewSecret12345')
 page.locator('#newauthentication form button[type=submit]').click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='restorepass'&&x[1]===1&&x[2]==='12345678'&&x[3]==='NewSecret12345')")
 print('PASS recovery dispatches code and new password together')
 page.evaluate("window.events.callEvent('cef.authentication.restoreStep',3)")
 page.wait_for_timeout(200)

 page.evaluate("window.accountStore.accountLogin(-1)")
 page.get_by_role('button',name='Регистрация',exact=True).click()
 page.get_by_role('heading',name='РЕГИСТРАЦИЯ').wait_for()
 print('registration inputs',page.locator('#newauthentication input').count())
 assert page.locator('#newauthentication input').count()==5
 for i,v in enumerate(['sample_login','sample@example.invalid','Test12345678','Test12345678','']):
  page.locator('#newauthentication input').nth(i).fill(v)
 page.locator('#newauthentication input').nth(3).press('Enter')
 page.wait_for_timeout(200)
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client:OnSignUpv2').length")==1
 print('PASS registration form dispatches exactly once')
 page.evaluate("window.listernEvent('isSendEmailMessage', true)")
 page.get_by_label('Код из письма',exact=True).fill('12345678')
 page.locator('.newauthentication__popup button[type=submit]').click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.registration.verify'&&x[1]==='12345678')")
 print('PASS registration confirmation dispatches eight-digit code')
 page.evaluate("window.listernEvent('isSendEmailMessage', false)")

 page.evaluate("window.router.setView('PlayerAtm',{number:'123',holder:'Preview User'})")
 page.wait_for_timeout(200)
 assert page.locator('.module_atm').count()==1
 print('PASS ATM route renders')
 page.evaluate('''window.accountStore.accountLogin("preview_user");
 window.accountStore.accountData(JSON.stringify({Login:"preview_user",LastSelectCharUUID:0,charsSlot:[777,-1,-2],chars:{777:{Data:{UUID:777,DeleteData:"-",FirstName:"Preview",LastName:"Player",LVL:1,EXP:0,FractionID:0,OrganizationID:0,houseId:"+",Money:100,BankMoney:100},ban:false}}}));
 window.router.setView("PlayerAuthentication");''')
 page.wait_for_timeout(300)
 page.evaluate("window.events.callEvent('cef.authentication.setView','Chars')")
 page.locator('.regal-character-details .regal-auth-primary').wait_for(timeout=10000)
 assert page.locator('.regal-figma-spawn').count()==0,'spawn selection must be explicit'
 page.locator('.regal-character-details .regal-auth-primary').focus(); page.keyboard.press('Enter')
 page.locator('.regal-spawn-card').first.wait_for(timeout=10000)
 assert page.locator('.regal-spawn-card').count()==2
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client:OnSelectCharacterv2')"),'Enter on character details also spawned player'
 page.locator('body').press('ArrowRight')
 assert page.locator('.regal-spawn-card[aria-pressed=true] strong').inner_text()=='Дома',page.locator('.regal-spawn-card[aria-pressed=true]').inner_text()
 page.locator('body').press('ArrowLeft')
 assert page.locator('.regal-spawn-card[aria-pressed=true] strong').inner_text()=='Место выхода',page.locator('.regal-spawn-card[aria-pressed=true]').inner_text()
 print('PASS explicit spawn step and keyboard reaches house and returns')
 page.locator('.regal-spawn-back').focus();page.keyboard.press('Enter')
 page.locator('.regal-character-details .regal-auth-primary').wait_for(timeout=5000)
 # Native buttons retain keyboard reachability; articles never nest actions inside a button.
 cards=page.locator('.regal-character-card')
 assert cards.count()==3
 first=cards.nth(0).locator('.regal-character-card-main')
 create=cards.nth(1).locator('.regal-character-card-main')
 locked=cards.nth(2).locator('.regal-character-card-main')
 for control in [first,create,locked]:
  assert control.evaluate("e=>e.tagName==='BUTTON' && e.tabIndex>=0 && !e.disabled && !e.querySelector('button,input,[role=button]')"),'card selection must be independent and keyboard reachable'
 assert cards.nth(1).locator('input').count()==0 and page.locator('.regal-editor input').count()==0,'inactive creation fields remain in keyboard navigation'
 page.evaluate("window.__regalCalls=[]")
 delete=cards.nth(0).locator('.regal-character-delete')
 delete.focus(); page.keyboard.press('Enter')
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.char.delete')")
 assert delete.inner_text()=='Подтвердить'
 assert delete.evaluate('e=>document.activeElement===e'),'confirmation lost keyboard focus'
 create.focus(); page.keyboard.press('Space')
 assert create.get_attribute('aria-pressed')=='true'
 gender=page.locator('.regal-editor').get_by_role('button',name='Женщина',exact=True)
 gender.focus(); page.keyboard.press('Enter')
 assert gender.get_attribute('aria-pressed')=='true'
 assert cards.nth(1).locator('input').count()==0,'personal data fields must be in editor, not card'
 first.focus(); page.keyboard.press('Space')
 assert first.get_attribute('aria-pressed')=='true'
 cards.nth(0).get_by_role('button',name='Удалить',exact=True).wait_for(timeout=5000)
 locked.focus(); page.keyboard.press('Enter')
 assert locked.get_attribute('aria-pressed')=='true'
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='buyNewSlot'||x[0]==='client.char.delete')"),'selecting a card triggered an irreversible action'
 print('PASS accessible character cards separate selection, gender, delete confirmation and locked-slot purchase')
 page.evaluate("window.accountStore.accountRedbucks(10000); window.router.setView('DonateSapper')")
 page.locator('#sapper .playZone .items button').first.wait_for(timeout=10000)
 assert page.locator('#sapper .playZone .items button').count()==35
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.view')")
 page.evaluate("window.events.callEvent('cef.sapper.state',JSON.stringify({Applied:false,Balance:10000,State:null}))")
 page.locator('#sapper input.rate').fill('100')
 page.locator('#sapper .input .btn').click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.bet'&&x[1]===100&&x[2]==='')")
 page.evaluate("window.events.callEvent('cef.sapper.state',JSON.stringify({Applied:true,Balance:9900,State:{Id:'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',Stake:100,Progress:0,Settled:false,LostRow:-1,Payout:0,Available:100,Revealed:[]}}))")
 assert page.locator('#sapper .items button.mine').count()==0
 page.locator('#sapper .playZone .items button').nth(2).click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.pick'&&x[1]==='aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa'&&x[2]===0&&x[3]===2)")
 page.evaluate("window.events.callEvent('cef.sapper.state',JSON.stringify({Applied:true,Balance:9900,State:{Id:'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',Stake:100,Progress:1,Settled:false,LostRow:-1,Payout:0,Available:110,Revealed:[1]}}))")
 assert page.locator('#sapper .items button.mine').count()==1
 page.locator('#sapper .input .btn').click()
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.cashout'&&x[1]==='aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa')")
 page.evaluate("window.events.callEvent('cef.sapper.state',JSON.stringify({Applied:true,Balance:10010,State:{Id:'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',Stake:100,Progress:1,Settled:true,LostRow:-1,Payout:110,Available:110,Revealed:[1]}}))")
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.end')")
 print('PASS Sapper preview sends only scoped choices and displays server revealed rows')
 page.evaluate("window.events.callEvent('cef.sapper.state',JSON.stringify({Applied:false,Balance:10000,State:{Id:'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb',Stake:100,Progress:2,Settled:false,LostRow:-1,Payout:0,Available:120,Revealed:[1,3]}}))")
 page.evaluate("window.router.setHud()")
 page.wait_for_timeout(200)
 assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.cashout'&&x[1]==='bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb')")
 print('PASS closing active Sapper view requests scoped settlement only')


 page.evaluate("window.router.setHud()")
 page.wait_for_timeout(200)
 page.evaluate("""window.charStore.charMoney(1000);
 window.router.updateStatic("PlayerInventory");
 window.events.callEvent("cef.inventory.InitTradeData","Preview Trader","cccccccccccccccccccccccccccccccc");""")
 trade=page.locator('.box-other-trade')
 trade.wait_for(timeout=10000)
 money=trade.locator('input').first
 money.fill('125')
 page.evaluate("""window.__regalCalls=[];
 window.events.callEvent("cef.inventory.tradeMoney","YourMoney",125,"cccccccccccccccccccccccccccccccc");
 window.events.callEvent("cef.inventory.tradeMoney","YourMoney",999,"dddddddddddddddddddddddddddddddd");""")
 assert money.input_value()=='125','stale trade money ignored'
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.gamemenu.inventory.tradeMoney')"),'server echo must not trigger remote again'
 page.evaluate('window.events.callEvent("cef.inventory.TradeUpdate",1,"cccccccccccccccccccccccccccccccc")')
 ready=trade.locator('.btn-box-trade .btn-trade').first
 assert ready.get_attribute('role')=='button','trade readiness is mouse-only'
 ready.focus(); page.keyboard.down('Enter')
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.gamemenu.inventory.trade')")
 page.keyboard.up('Enter'); page.keyboard.press('Enter')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.trade'&&x[1]===1&&x[2]==='cccccccccccccccccccccccccccccccc').length")==1,'cash-only readiness dispatched twice or without scoped receipt'
 page.evaluate('window.events.callEvent("cef.inventory.TradeUpdate",-1,"cccccccccccccccccccccccccccccccc")')
 page.evaluate('window.events.callEvent("cef.inventory.TradeUpdate",0,"dddddddddddddddddddddddddddddddd")')
 confirm=trade.locator('.btn-box-trade .btn-trade').first
 confirm.focus(); page.keyboard.press('Space'); page.keyboard.press('Space')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.trade'&&x[1]===2&&x[2]==='cccccccccccccccccccccccccccccccc').length")==1,'confirmation repeated or stale status not ignored'
 cancel=trade.locator('.btn-box-trade .btn-trade.red')
 cancel.focus(); page.keyboard.press('Enter')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.trade'&&x[1]===0&&x[2]==='cccccccccccccccccccccccccccccccc').length")==1
 print('PASS keyboard trade readiness, confirmation and cancellation are singly scoped')
 print('PASS cash-only trade uses the correct receipt, ignores stale events and avoids echo loop')
 # Real keyboard context action on an actual occupied inventory slot, not empty slots.
 page.evaluate('''window.events.callEvent("cef.inventory.Close");
 window.events.callEvent("cef.inventory.InitData",JSON.stringify({inventory:[{Index:0,ItemId:5,Count:3,SqlId:123,Data:""}]})); window.__regalCalls=[];''')
 slot=page.locator('.regal-personal-grid .box-item').first
 assert slot.get_attribute('role')=='button'
 assert page.locator('.regal-personal-grid .box-item').nth(1).get_attribute('role') is None
 slot.focus(); page.keyboard.press('Enter')
 context=page.locator('.box-use')
 context.wait_for(timeout=10000)
 assert context.locator('[role=button]').first.evaluate('e=>document.activeElement===e')
 drop=context.get_by_role('button',name='выбросить',exact=True)
 drop.focus(); page.keyboard.press('Enter')
 stack=page.locator('.box-stack')
 stack.wait_for(timeout=10000)
 amount=stack.locator('input[type=number]')
 amount.fill('3')
 apply=stack.locator('.btn-slap')
 apply.focus(); page.keyboard.press('Space')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.stack'&&x[1]==='inventory'&&x[2]===0&&x[3]===1&&x[4]===3).length")==1,'drop full stack has incorrect quantity'
 slot.focus(); page.keyboard.press('Enter')
 context.wait_for(timeout=10000)
 page.evaluate('''window.events.callEvent("cef.inventory.UpdateSlot","inventory",0,JSON.stringify({ItemId:7,Count:1,SqlId:124,Data:""}),false)''')
 context.wait_for(state='detached',timeout=10000)
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.stack').length")==1
 print('PASS occupied slot opens keyboard context, full quantity preserved, replacement cancels stale context')
 # Existing mouse context interaction must survive explicit Slot callback migration.
 slot.click(button='right')
 context.wait_for(timeout=10000)
 assert context.get_by_role('button',name='выбросить',exact=True).is_visible()
 page.mouse.click(10,10)
 context.wait_for(state='detached',timeout=10000)
 slot.focus(); page.keyboard.press('Enter')
 context.wait_for(timeout=10000)
 page.keyboard.press('Escape')
 context.wait_for(state='detached',timeout=10000)
 assert slot.evaluate('e=>document.activeElement===e')
 print('PASS mouse context opens and closes, keyboard Escape returns focus')
 # Check all approved images decode in the actual client preview. The skipped
 # IDs keep the previous neutral fallback; the actual inventory slots must use
 # category art only when there is no more specific local variant.
 import json
 from pathlib import Path
 catalog=json.loads((Path(__file__).parent/'inventory-icon-catalog.json').read_text())
 result=page.evaluate("""async ({approved, skipped})=>{
   const checks=[];
   for(let start=0;start<approved.length;start+=20){
     checks.push(...await Promise.all(approved.slice(start,start+20).map(id=>new Promise(resolve=>{
       const expected='cloud/inventoryItems/items/'+id+'.png';
       const url=window.regalAssets.image(expected);
       const img=new Image();
       img.onload=()=>resolve(url===expected&&img.naturalWidth===512&&img.naturalHeight===512);
       img.onerror=()=>resolve(false);
       img.src=url;
     }))));
   }
   return {approved:checks.filter(Boolean).length, skipped:skipped.filter(id=>
       window.regalAssets.image('cloud/inventoryItems/items/'+id+'.png')==='cloud/fallback/image.svg').length};
 }""",{'approved':list(catalog['approved']),'skipped':list(catalog['skipped'])})
 assert result=={'approved':250,'skipped':70},result
 page.evaluate("""window.events.callEvent('cef.inventory.InitData',JSON.stringify({inventory:[
    {Index:0,ItemId:2,Count:1,SqlId:125,Data:''},
    {Index:1,ItemId:-5,Count:1,SqlId:126,Data:'40_0_true'},
    {Index:2,ItemId:220,Count:1,SqlId:127,Data:'sultan'},
    {Index:3,ItemId:100,Count:1,SqlId:128,Data:''}
 ]}));""")
 page.wait_for_function("""()=>{
   const p=[...document.querySelectorAll('.regal-personal-grid .box-item .item-png')].map(e=>e.style.backgroundImage);
   return p.some(x=>x.includes('inventoryItems/items/2.png'))&&
     p.some(x=>x.includes('inventoryItems/items/-5.png'))&&
     p.some(x=>x.includes('inventoryItems/items/220.png'))&&
     p.some(x=>x.includes('cloud/fallback/image.svg'));
 }""",timeout=10000)
 print('PASS all 250 approved PNGs decoded by Chromium, 70 omitted IDs preserved the existing fallback')
 print('PASS live inventory slot paths: gas can, generic clothing, generic car voucher and unchanged omitted icon')

 page.evaluate("window.router.setHud()")
 page.wait_for_timeout(200)
 # F2 is a separate character view and must never render inventory or its navigation.
 page.evaluate('''window.charStore.charData(JSON.stringify({UUID:777,Name:"Preview Player",Login:"preview_user",VipLvl:0,Warns:0,LVL:1,EXP:0,WorkID:0,Money:1000,BankMoney:100,Licenses:[1,0,0,0,0,0,0,0,0],TodayTime:30,MonthTime:90,YearTime:120,TotalTime:180}));window.charStore.charUUID(777);window.charStore.charName("Preview Player");window.charStore.charLVL(1);window.charStore.charEXP(0);window.router.updateStatic("PlayerGameMenu");''')
 shell=page.locator('.regal-character-shell');shell.wait_for(timeout=10000)
 assert page.locator('.box-inventory').count()==0,'F2 unexpectedly displays inventory'
 assert page.get_by_role('button',name='Персонаж',exact=True).get_attribute('aria-current')=='page'
 timing=page.locator('.regal-stat-progress')
 assert 'До +1 EXP' not in timing.inner_text(),'passive timing shown before server snapshot'
 page.evaluate("window.charStore.passiveXpMilliseconds(3599999)")
 timing.get_by_text('До +1 EXP: 1 мин.',exact=True).wait_for(timeout=10000)
 page.evaluate("window.charStore.passiveXpMilliseconds(3600000)")
 assert timing.get_by_text('До +1 EXP: 1 мин.',exact=True).is_visible(),'invalid remainder replaced committed state'
 page.evaluate("window.charStore.passiveXpMilliseconds(0)")
 timing.get_by_text('До +1 EXP: 60 мин.',exact=True).wait_for(timeout=10000)
 page.evaluate("window.charStore.passiveXpActive(false)")
 timing.get_by_text('До +1 EXP: 60 мин. (пауза)',exact=True).wait_for(timeout=10000)
 page.evaluate("window.charStore.passiveXpActive('true')")
 assert timing.get_by_text('До +1 EXP: 60 мин. (пауза)',exact=True).is_visible()
 page.evaluate("window.charStore.passiveXpActive(true)")
 timing.get_by_text('До +1 EXP: 60 мин.',exact=True).wait_for(timeout=10000)
 print('PASS dedicated F2 character stats: passive XP countdown and pause use valid server snapshots only')
 tab=page.get_by_role('button',name='Лицензии',exact=True)
 tab.focus();page.keyboard.down('Enter');assert tab.get_attribute('aria-current')!= 'page'
 page.keyboard.up('Enter');assert tab.get_attribute('aria-current')=='page'
 assert page.locator('.regal-license-button').count()==9
 page.evaluate("window.router.updateStatic('PlayerInventory')")
 page.locator('.box-inventory').wait_for(timeout=10000)
 assert page.locator('.regal-character-shell').count()==0,'I exposes character navigation'
 print('PASS F2 tabs select on keyboard release; I remains inventory-only')
 page.evaluate("window.router.setView('BusinessAutoShop')")
 shop=page.locator('#autoshop')
 shop.wait_for(timeout=10000)
 page.evaluate('''window.authShop.data(JSON.stringify([{modelName:"Preview A",index:11,price:100,gosPrice:100,speed:30,boost:2,seat:2},{modelName:"Preview B",index:22,price:200,gosPrice:200,speed:50,boost:3,seat:4}])); window.__regalCalls=[];''')
 sort=shop.get_by_role('button',name='Сортировать по цене',exact=True)
 sort.focus(); page.keyboard.press('Space')
 assert shop.locator('.box-list .box-item').first.inner_text().startswith('Preview B')
 assert sort.get_attribute('aria-pressed')=='true'
 car=shop.locator('.box-list .box-item').first
 car.focus(); page.keyboard.press('Enter')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='auto'&&x[1]==='model'&&x[2]===22).length")==1
 color=shop.get_by_role('button',name='Красный',exact=True)
 color.focus(); page.keyboard.press('Space')
 assert color.get_attribute('aria-pressed')=='true'
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='auto'&&x[1]==='color'&&x[2]===2).length")==1
 print('PASS autoshop keyboard sorting, selection and paint preview without purchase')
 page.evaluate("window.router.setView('PlayerClothesEditor')")
 arrow=page.get_by_role('button',name='Следующий компонент одежды',exact=True)
 arrow.wait_for(timeout=10000)
 page.evaluate("window.__regalCalls=[]")
 arrow.focus(); page.keyboard.down('Enter')
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.clothesEditor.update')")
 page.keyboard.up('Enter')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.clothesEditor.update').length")==1
 print('PASS clothing component arrow sends one scoped update on key release')
 page.evaluate("window.router.setHud(); window.regalNavigation.setOpen(true,1,window.__gpsCatalog)")
 gps=page.locator('#regal-navigation')
 important=gps.get_by_role('button',name='Важное',exact=True)
 important.wait_for(timeout=10000)
 rows=gps.locator('.nav-row')
 assert rows.count()==2
 important.focus();page.keyboard.down('Enter')
 assert rows.count()==2,'category acted before release'
 page.keyboard.up('Enter')
 assert rows.count()==1
 school=gps.get_by_role('button',name='Место Автошкола',exact=True)
 school.wait_for(timeout=10000)
 school.focus();page.keyboard.down('Space')
 assert gps.get_by_role('button',name='Построить маршрут',exact=True).count()==0
 assert page.evaluate("window.__gpsSelections.length")==0
 page.keyboard.up('Space')
 go=gps.get_by_role('button',name='Построить маршрут',exact=True)
 go.wait_for(timeout=10000)
 assert gps.get_by_text('320 м по прямой',exact=True).count()==1
 assert page.evaluate("window.__gpsSelections.length")==0
 page.evaluate("window.__regalCalls=[]")
 go.focus();page.keyboard.down('Enter')
 assert page.evaluate("window.__gpsSelections.length")==0
 page.keyboard.up('Enter')
 page.wait_for_function("window.__gpsSelections.length===1")
 page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.navigation.close'&&x[1]===1)")
 assert page.evaluate("window.__gpsSelections")==[{'session':1,'revision':12,'key':'0:0:0'}]
 assert page.evaluate("window.__gpsWaypoints")==[{'x':435.8382,'y':-984.11847,'z':0}]
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='createWaypoint')"),'CEF bypassed the guarded client route RPC'
 print('PASS GPS direct-open, Important, driving school exact catalogue revision/key and resolved waypoint on keyboard release')
 page.evaluate("window.regalNavigation.setOpen(false,1)")
 gps.wait_for(state='detached',timeout=10000)
 page.evaluate("window.hudStore.isHudNewPhone(true)")
 phone=page.locator('#newphone')
 phone.wait_for(timeout=10000)
 phone.get_by_role('button',name='Разблокировать телефон',exact=True).click()
 app=phone.get_by_role('button',name='Телефон',exact=True)
 app.focus(); page.keyboard.press('Enter')
 row=phone.locator('.newphone__recent_element')
 row.wait_for(timeout=10000)
 call=phone.get_by_role('button',name='Позвонить: Preview Contact',exact=True)
 info=phone.get_by_role('button',name='Информация: Preview Contact',exact=True)
 assert not call.locator('[role=button]').count()
 assert not row.get_attribute('role')
 page.evaluate("window.__regalCalls=[]")
 info.focus(); page.keyboard.press('Enter')
 phone.locator('.regal-recent-detail').get_by_text('Preview Contact',exact=True).wait_for(timeout=10000)
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.call')")
 phone.get_by_role('button',name='Контакт',exact=True).click()
 phone.locator('.newphone__contacts_name').get_by_text('Preview Contact',exact=True).wait_for(timeout=10000)
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.call')"),'info key unexpectedly initiated call'
 phone.get_by_role('button',name='Добавить контакт',exact=True).focus(); page.keyboard.press('Space')
 popup=phone.locator('.newphone__dial_popup')
 popup.wait_for(timeout=10000)
 popup.get_by_role('button',name='Закрыть добавление контакта',exact=True).focus(); page.keyboard.press('Enter')
 popup.wait_for(state='detached',timeout=10000)
 print('PASS recent-call information is independent of call action and contact popup forwarding works')
 dial=phone.locator('.newphone__call_selector').nth(2)
 dial.wait_for(timeout=10000)
 dial.focus(); page.keyboard.press('Space')
 number=phone.locator('.newphone__dial_input')
 number.wait_for(timeout=10000)
 for digit in ['1','2','3']:
  key=phone.get_by_role('button',name=digit,exact=True)
  key.focus(); page.keyboard.press('Enter')
 assert number.input_value()=='123'
 backspace=phone.get_by_role('button',name='Удалить последнюю цифру',exact=True)
 backspace.focus(); page.keyboard.press('Space')
 assert number.input_value()=='12'
 add=phone.get_by_role('button',name='Добавить контакт',exact=True)
 add.focus(); page.keyboard.press('Space')
 popup=phone.locator('.newphone__dial_popup')
 popup.wait_for(timeout=10000)
 close=popup.get_by_role('button',name='Закрыть добавление контакта',exact=True)
 close.focus(); page.keyboard.press('Enter')
 popup.wait_for(state='detached',timeout=10000)
 assert number.input_value()=='12'
 print('PASS phone add-contact close callback works through keyboard without changing typed number')
 home=phone.get_by_role('button',name='Главный экран телефона',exact=True)
 home.focus(); page.keyboard.press('Enter')
 assert app.is_visible(),'phone home did not return to launch screen'
 print('PASS phone launches, dials and deletes digits, returns home by keyboard')
 setting=phone.get_by_role('button',name='Настройки',exact=True)
 setting.focus(); page.keyboard.press('Enter')
 air=phone.get_by_role('switch',name='Авиарежим',exact=True)
 air.wait_for(timeout=10000)
 page.evaluate("window.__regalCalls=[]; window.__originalDelay=window.loaderData.delay; window.loaderData.delay=()=>true")
 air.focus(); page.keyboard.press('Space')
 assert air.is_checked()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.settings.air').length")==1
 page.evaluate("window.loaderData.delay=()=>false")
 page.keyboard.press('Space')
 assert air.is_checked(),'rate-limited switch visually toggled without sending a request'
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.settings.air').length")==1
 page.evaluate("window.loaderData.delay=window.__originalDelay")
 print('PASS native phone switch activates once and restores checked state after rate limit')
 page.evaluate("window.hudStore.isHudNewPhone(false); window.hudStore.isWalkietalkie(true)")
 volume=page.get_by_role('button',name='Увеличить громкость рации',exact=True)
 volume.wait_for(timeout=10000)
 page.wait_for_timeout(600)
 page.evaluate("window.__regalCalls=[]")
 volume.focus(); page.keyboard.press('Space')
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='chatconfig').length")==1
 print('PASS walkie-talkie volume sends one update on keyboard activation')
 page.evaluate("window.hudStore.isWalkietalkie(false); window.charStore.charLVL(3); window.charStore.charEXP(6); void window.updateLevel()")
 progress=page.locator('.hudevo__level')
 progress.get_by_text('До следующего уровня осталось 10 EXP',exact=True).wait_for(timeout=10000)
 page.evaluate("window.charStore.charEXP(15)")
 progress.get_by_text('До следующего уровня осталось 1 EXP',exact=True).wait_for(timeout=10000)
 print('PASS HUD remaining XP uses level-plus-one times four and updates from current state')
 needs=page.locator('.survival-needs')
 assert needs.count()==0,'needs should be hidden before a valid server snapshot'
 page.evaluate("window.hudStore.isPlayer(true); window.charStore.survivalNeeds(98,42)")
 assert needs.count()==0,'noncritical needs must not clutter HUD'
 page.evaluate("window.charStore.survivalNeeds(98,0)")
 thirst=page.locator('[data-need="thirst"]')
 hunger=page.locator('[data-need="hunger"]')
 thirst.wait_for(timeout=10000)
 assert thirst.get_attribute('aria-label')=='Жажда: 0%' and hunger.count()==0
 page.evaluate("window.charStore.survivalNeeds(-1,101)")
 assert thirst.get_attribute('aria-label')=='Жажда: 0%' and hunger.count()==0,'invalid snapshot changed confirmed needs'
 page.evaluate("window.charStore.survivalNeeds(0,0)")
 hunger.wait_for(timeout=10000)
 assert hunger.get_attribute('aria-label')=='Голод: 0%' and thirst.get_attribute('aria-label')=='Жажда: 0%'
 assert needs.locator('.need').count()==2
 page.evaluate("window.hudStore.isPlayer(false)")
 needs.wait_for(state='detached',timeout=10000)
 page.evaluate("window.hudStore.isPlayer(true)")
 hunger.wait_for(timeout=10000)
 page.evaluate("window.charStore.survivalNeeds(1,1)")
 needs.wait_for(state='detached',timeout=10000)
 print('PASS HUD survival displays only confirmed critical needs, rejects invalid snapshots and hides recovered needs')
 # The actual station component captures the native server quote at mount.
 token_a='a'*32
 token_b='b'*32
 fixture={"bizId":18,"x":-70.15056,"y":-1760.3136,"z":28.41404,"address":"Davis Avenue","model":"coquette4","displayName":"Coquette D10","fuel":18,"maxFuel":60,"unitPrice":12,"stock":100,"cash":1000,"governmentLiters":0}
 page.evaluate("([t,d])=>{window.stationFuelQuote=t;window.stationFuelDisplay=d;window.__regalCalls=[];window.router.setView('PlayerGasStation')}",[token_a,fixture])
 gas=page.locator('.petrol-menu')
 gas.wait_for(timeout=10000)
 assert gas.get_by_role('button',name='Заправить',exact=True).is_disabled()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='petrol').length")==0
 gas.get_by_role('spinbutton',name='Количество литров').fill('25')
 assert gas.locator('.fuel-total').inner_text()=='$300'
 gas.get_by_role('button',name='Заправить',exact=True).click()
 assert gas.get_by_role('button',name='Запрос обрабатывается…').is_disabled()
 assert page.evaluate("(t)=>window.__regalCalls.filter(x=>x[0]==='petrol').length===1&&window.__regalCalls.some(x=>x[0]==='petrol'&&x[1]===t&&x[2]===25)",token_a)
 print('PASS station validates quantity and sends exact quote once')
 page.evaluate("window.router.setHud()")
 gas.wait_for(state='detached',timeout=10000)
 page.evaluate("([t,d])=>{window.stationFuelQuote=t;window.stationFuelDisplay=d;window.__regalCalls=[];window.router.setView('PlayerGasStation')}",[token_b,fixture])
 gas.wait_for(timeout=10000)
 gas.get_by_role('button',name='Полный бак',exact=True).click()
 gas.get_by_role('button',name='Заправить',exact=True).click()
 assert page.evaluate("(t)=>window.__regalCalls.filter(x=>x[0]==='petrol.full').length===1&&window.__regalCalls.some(x=>x[0]==='petrol.full'&&x[1]===t)&&!window.__regalCalls.some(x=>x[0]==='petrol.gov')",token_b)
 print('PASS remounted station captures new token and full purchase is single-use')
 print('page errors:',errors[:10])
 assert not errors,errors
 browser.close()
