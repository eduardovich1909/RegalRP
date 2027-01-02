"""Actual packaged tablet property apps, scoped server/native fixtures, no real money or GTA."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_PROPERTY_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(10000)
  errs=[];page.on('pageerror',lambda e:errs.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
  window.__catalog={state:'ready',scope:123,rows:[{type:0,isOwner:false,id:128},{type:1,isOwner:true,id:72},{type:1,isOwner:true,id:94}]};
  window.__house={id:128,scope:123,isOwner:false,price:850000};
  window.__houseSnapshot={houseData:window.__house,menuAccess:['leavehouse'],residentsData:{},residentActions:{$self:['leave']},upgradeActions:[],residentResult:null,revision:1};window.__biz={id:94,scope:123,type:0,cash:248500,pribil:25000,zatratq:6750,sellPrice:1200000,whCount:30,whMaxCount:100,whPriceMaxCount:700};window.__products=[{name:"Аптечка",count:30,maxCount:100,price:25,defaultPrice:20,otherPrice:10,minPrice:15,maxPrice:40,itemId:1,productType:0}];window.__orders=[];
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);
    if(args[0]==='client.tablet.property.action'&&args[2]==='loadProperty')setTimeout(()=>window.listernEvent('phoneMainPropertyLoad'),10);
    if(args[0]==='client.tablet.property.action'&&args[2]==='house.load')setTimeout(()=>window.listernEvent('phoneHouseInit'),10);
    if(args[0]==='client.tablet.property.action'&&args[2]==='business.load')setTimeout(()=>window.listernEvent('phoneBusinessInit'),10);
    if(args[0]==='client.tablet.property.action'&&args[2]==='business.loadStats')setTimeout(()=>window.listernEvent('phoneBusinessStatsInit',JSON.stringify([['2027-01-01',1200],['2027-01-02',2450],['2027-01-03',1990]]),'[]','[]'),10);
    if(args[0]==='client.tablet.close')window.regalTablet.setOpen(false,args[1]);
    if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;
    const mock={'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]','rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18}),'rpc.phone.getWeather':'[]','rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false}),
    'rpc.phone.propertyCatalog':JSON.stringify(window.__catalog),'rpc.phone.house.snapshot':JSON.stringify(window.__houseSnapshot),'rpc.phone.house.houseData':JSON.stringify(window.__house),'rpc.phone.house.getStats':'["leavehouse"]','rpc.phone.house.residentsData':'{}',
    'rpc.phone.business.getStats':JSON.stringify(window.__biz),'rpc.phone.business.getOrders':JSON.stringify(window.__orders),'rpc.phone.business.getProducts':JSON.stringify(window.__products),'rpc.phone.business.getType':0};
    const args2=req.args||req.arg||req.data;let key=req.name==='rpc.tablet.property.read'&&Array.isArray(args2)?'rpc.phone.'+args2[1]:req.name;
    if(key==='rpc.phone.business.getProduct')mock[key]=JSON.stringify(window.__products.find(p=>p.name===args2[2])||null);
    if(key==='rpc.phone.business.getOrder')mock[key]=JSON.stringify(window.__orders.find(p=>p.name===args2[2])||null);
    if(Object.hasOwn(mock,key)){const deliver=()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:mock[key]}));if(key==='rpc.phone.business.getOrder'&&window.__holdOrder)window.__releaseOrder=deliver;else setTimeout(deliver,0);}
  },invoke:()=>{}};""")
  page.goto(URL,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(123);window.regalTablet.setOpen(true,1,123)")
  root=page.get_by_role('region',name='Планшет REGAL');root.wait_for();cards=root.locator('.rt-item')
  # Real launcher, only existing apps; no fake job/auction/progression routes.
  assert root.locator('.rt-nav').count()==0
  assert root.locator('.rt-apps .rt-app').count()==3
  assert root.locator('.rt-apps .rt-app').get_by_text('Мой дом',exact=True).count()==1
  assert root.locator('.rt-apps .rt-app').get_by_text('Мой бизнес',exact=True).count()==1
  assert root.locator('.rt-apps .rt-app').get_by_text('Моя семья',exact=True).count()==1
  page.wait_for_function("document.querySelector('.rt-widget-values')?.textContent.includes('2')")
  values=root.locator('.rt-widget-values strong');assert values.all_inner_texts()==['1','2']
  if snapshot:root.screenshot(path=f'{snapshot}/launcher-{width}.png')
  root.get_by_role('button',name='Открыть список домов',exact=True).click();cards.first.wait_for();assert cards.count()==1
  root.get_by_role('button',name='Главная',exact=True).click();assert root.locator('.rt-nav').count()==0
  page.evaluate("window.charStore.charOrganizationID(17)")
  root.get_by_role('button',name='Моя семья',exact=True).click()
  page.wait_for_function("window.__regalCalls.some(c=>c[0]==='client.tablet.family.load')")
  page.evaluate("""window.__familyRequest=window.__regalCalls.filter(c=>c[0]==='client.tablet.family.load').at(-1)[2];window.__familyFixture=JSON.stringify({id:17,name:"O'Connor",role:'Лидер',balance:85000,warehouse:true,members:[{id:123,name:'Artem Hayes',rank:'Лидер',online:true},{id:456,name:'Alex Morgan',rank:'Участник',online:false}]});window.listernEvent('regal.tablet.family',1,window.__familyRequest,456,17,window.__familyFixture)""")
  assert root.get_by_text("O'Connor",exact=True).count()==0
  page.evaluate("window.listernEvent('regal.tablet.family',1,window.__familyRequest,123,17,window.__familyFixture)")
  root.get_by_text("O'Connor",exact=True).wait_for();assert root.locator('.rt-family-member').count()==2
  # F2 palette without altering the app routes; real local filtering of authoritative roster.
  assert root.locator('.rt-nav').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
  assert root.locator('.rt-nav button.active').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(19, 19, 21)'
  assert root.locator('.rt-nav button:not(.active)').first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(8, 8, 9)'
  search=root.get_by_role('textbox',name='Поиск участника');search.fill('morgan');assert root.locator('.rt-family-member').count()==1
  assert root.get_by_text('Alex Morgan',exact=True).is_visible()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.inputFocus'&&c[1]===1&&c[2]===true)")
  root.get_by_role('button',name='Онлайн',exact=True).click();assert root.locator('.rt-family-member').count()==0
  root.get_by_text('Участники не найдены.',exact=True).wait_for()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.inputFocus'&&c[1]===1&&c[2]===false)")
  search.fill('');assert root.locator('.rt-family-member').count()==1
  root.get_by_role('button',name='Все',exact=True).click();assert root.locator('.rt-family-member').count()==2
  if snapshot:root.screenshot(path=f'{snapshot}/family-{width}.png')
  root.get_by_role('button',name='Управление семьёй ›',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.family.manage'&&c[1]===1&&c[2]===17)")
  search.fill('Artem');focus_count=page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.tablet.property.inputFocus'&&c[2]===false).length")
  page.evaluate("window.charStore.charOrganizationID(0)")
  page.wait_for_function("window.__regalCalls.filter(c=>c[0]==='client.tablet.family.load').at(-1)[2]>window.__familyRequest")
  page.evaluate("window.listernEvent('regal.tablet.family',1,window.__familyRequest,123,17,window.__familyFixture)")
  assert root.get_by_text("O'Connor",exact=True).count()==0
  page.evaluate("window.listernEvent('regal.tablet.family',1,window.__regalCalls.filter(c=>c[0]==='client.tablet.family.load').at(-1)[2],123,0,'null')")
  root.get_by_text('Вы не состоите в семье.',exact=True).wait_for();assert root.get_by_role('button',name='Управление семьёй ›',exact=True).count()==0
  assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.tablet.property.inputFocus'&&c[2]===false).length")>focus_count
  root.get_by_role('button',name='Главная',exact=True).click()
  root.get_by_role('button',name='Мой дом',exact=True).click();cards.first.wait_for();assert cards.count()==1
  assert root.get_by_text('Загрузка имущества…',exact=True).count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='loadProperty'&&c[3]===false)")
  assert cards.first.get_by_text('Подселённый',exact=True).count()==1
  assert root.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(11, 12, 14)'
  if snapshot:root.screenshot(path=f'{snapshot}/list-{width}.png')
  cards.first.click();root.get_by_text('Гос. стоимость',exact=True).wait_for();assert root.get_by_text('Подселённый',exact=True).count()==1
  assert root.get_by_role('button',name='Выселиться',exact=True).count()==1
  assert root.get_by_text('Продать за',exact=False).count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.load'&&c[3]===128)")
  if snapshot:root.screenshot(path=f'{snapshot}/house-{width}.png')
  # Actual owner views: authoritative data and capabilities, no optimistic mutation.
  root.get_by_role('button',name='Назад к имуществу',exact=True).click();cards.first.wait_for()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='loadProperty'&&c[3]===true)")
  page.evaluate("""window.__houseSnapshot={houseData:{id:128,scope:123,isOwner:true,price:240000,sellPrice:96000},menuAccess:['roommates','upgrades','removeall','sell'],residentsData:{Alex_Morgan:{Date:'2026-12-30T18:25:00Z',isFurniture:false,isPark:true},Daniel_Reed:{Date:'2026-12-31T21:15:00Z',isFurniture:true,isPark:false}},residentActions:{Alex_Morgan:['isFurniture','isPark','dell'],Daniel_Reed:['isFurniture','isPark','dell']},upgradeActions:[1,2],revision:2,residentResult:null};window.__catalog.rows[0].isOwner=true;""")
  # Reload to pick up server owner catalogue; retain only actual capabilities.
  page.evaluate("window.listernEvent('phoneMainPropertyLoad')")
  cards.first.get_by_text('Личный',exact=True).wait_for();cards.first.click();root.get_by_text('Дом №128',exact=True).wait_for()
  root.get_by_role('button',name='Жильцы',exact=False).wait_for();assert root.get_by_role('button',name='Жильцы',exact=False).count()==1
  assert root.get_by_role('button',name='Открыть / закрыть',exact=False).count()==0
  if snapshot:root.screenshot(path=f'{snapshot}/house-owner-{width}.png')
  root.get_by_role('button',name='Жильцы',exact=False).click()
  root.get_by_text('Alex Morgan',exact=True).wait_for()
  if snapshot:root.screenshot(path=f'{snapshot}/residents-{width}.png')
  root.get_by_role('button',name='Alex Morgan',exact=False).click()
  toggle=root.get_by_role('switch',name='Доступ к мебели',exact=True);assert toggle.get_attribute('aria-checked')=='false'
  if snapshot:root.screenshot(path=f'{snapshot}/resident-{width}.png')
  toggle.click();assert toggle.get_attribute('aria-checked')=='false' and toggle.is_disabled()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.rAccess'&&c[3]==='Alex_Morgan'&&c[4]==='isFurniture')")
  page.evaluate("window.__houseSnapshot.residentsData.Alex_Morgan.isFurniture=true;window.__houseSnapshot.revision++;window.__houseSnapshot.residentResult=true;window.listernEvent('phoneHouseInit')")
  toggle.wait_for();page.wait_for_function("document.querySelector('[aria-label=\"Доступ к мебели\"]').getAttribute('aria-checked')==='true'")
  page.wait_for_timeout(1100)
  # A silent native/server timeout must surface a bounded, explicit refresh of the exact house.
  park=root.get_by_role('switch',name='Доступ к парковке',exact=True);assert park.get_attribute('aria-checked')=='true';park.click()
  retry=root.get_by_role('button',name='Обновить данные дома',exact=True);retry.wait_for(timeout=10000)
  assert park.get_attribute('aria-checked')=='true' and park.is_disabled()
  previous=page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.load'&&c[3]===128).length")
  retry.click();root.get_by_role('button',name='Жильцы',exact=False).wait_for()
  assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.load'&&c[3]===128).length")>previous
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.close')")
  root.get_by_role('button',name='Жильцы',exact=False).click();root.get_by_role('button',name='Alex Morgan',exact=False).click()
  assert root.get_by_role('switch',name='Доступ к парковке',exact=True).get_attribute('aria-checked')=='true'
  root.get_by_role('button',name='Выселить',exact=True).click();confirm=root.get_by_role('dialog',name='Подтверждение выселения');confirm.wait_for()
  if snapshot:root.screenshot(path=f'{snapshot}/eviction-{width}.png')
  confirm.get_by_role('button',name='Отмена',exact=True).click();assert confirm.count()==0
  root.get_by_role('button',name='Выселить',exact=True).click();confirm.get_by_role('button',name='Выселить',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.rDell'&&c[3]==='Alex_Morgan')")
  assert root.get_by_text('Alex Morgan',exact=True).count()==1
  page.evaluate("delete window.__houseSnapshot.residentsData.Alex_Morgan;window.__houseSnapshot.revision++;window.__houseSnapshot.residentResult=true;window.listernEvent('phoneHouseInit')")
  root.get_by_text('Daniel Reed',exact=True).wait_for();assert root.get_by_text('Alex Morgan',exact=True).count()==0
  root.get_by_role('button',name='Дом №128',exact=False).click();root.get_by_role('button',name='Улучшения дома',exact=False).click()
  root.get_by_text('Домашняя аптечка',exact=True).wait_for();assert root.locator('.rh-upgrade-art img').count()==2
  page.wait_for_function("Array.from(document.querySelectorAll('.rh-upgrade-art img')).every(i=>i.complete&&i.naturalWidth>0)")
  if snapshot:root.screenshot(path=f'{snapshot}/upgrades-{width}.png')
  root.get_by_role('button',name='Купить',exact=True).first.click();assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.fBuy'&&c[3]==='Домашняя аптечка')")
  root.get_by_role('button',name='Дом №128',exact=False).click();root.get_by_role('button',name='Продать за',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='house.action'&&c[3]==='sell')")
  page.evaluate("window.regalTablet.setOpen(false,1);window.router.setPopUp('PopupConfirm',{title:'Подтверждение',text:'Quote',houseSale:{id:128,amount:96000}})")
  root.wait_for(state='hidden')
  sale=page.get_by_role('dialog',name='Продажа недвижимости');sale.wait_for();assert '96' in sale.locator('.regal-house-sale-quote strong').inner_text()
  if snapshot:sale.screenshot(path=f'{snapshot}/sale-{width}.png')
  sale.get_by_role('button',name='Отмена',exact=True).click();assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client:OnDialogCallback'&&c[1]===false)")
  page.evaluate("window.router.setPopUp();window.regalTablet.setOpen(true,2,123)")
  root.wait_for()
  back=root.get_by_role('button',name='Назад к имуществу',exact=True)
  root.get_by_role('button',name='Мой бизнес',exact=True).click();cards.first.wait_for();assert cards.count()==2
  cards.last.click();root.get_by_text('Прибыль сегодня',exact=True).wait_for()
  assert '18' in root.locator('.rp-profit b').inner_text() and '250' in root.locator('.rp-profit b').inner_text()
  assert root.locator('.rp-profit b').evaluate('e=>getComputedStyle(e).whiteSpace')=='nowrap'
  assert root.get_by_role('button',name='Активные заказы',exact=False).count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='business.load'&&c[3]===94)")
  if snapshot:root.screenshot(path=f'{snapshot}/business-{width}.png')
  # Real stock, price and order views preserve exact business/product identity.
  root.get_by_role('button',name='Склад',exact=False).click()
  root.get_by_text('Аптечка',exact=True).wait_for()
  if snapshot:
   page.wait_for_timeout(450);root.screenshot(path=f'{snapshot}/stock-{width}.png')
  root.get_by_text('Заказать все за',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='business.maxProducts')")
  root.get_by_text('Аптечка',exact=True).click();root.get_by_text('Изменить наценку',exact=True).click()
  inp=root.get_by_placeholder('Введите наценку');inp.fill('31');root.get_by_text('Обновить',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='business.extraCharge'&&c[3]==='Аптечка'&&c[4]===31)")
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.inputFocus'&&c[2]===true)")
  root.get_by_text('Назад',exact=True).click();root.get_by_text('Заказать',exact=True).click()
  root.get_by_placeholder('Введите количество').fill('12');root.get_by_text('Заказать',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='business.addOrder'&&c[3]==='Аптечка'&&c[4]===12)")
  # Simulated server acknowledgment, not optimistic UI mutation.
  root.get_by_text('Изменить наценку',exact=True).wait_for()
  page.evaluate("window.__products[0].isOrder=true;window.__products[0].uidOrder=777;window.__orders=[{uid:777,name:'Аптечка',count:12,price:120,itemId:1,productType:0}];window.listernEvent('phoneBusinessUpdate')")
  root.get_by_text('Отменить заказ',exact=True).wait_for();root.get_by_text('Назад',exact=True).click();root.get_by_text('Назад',exact=True).click()
  root.get_by_role('button',name='Активные заказы',exact=False).click();root.get_by_text('№777',exact=True).wait_for()
  page.evaluate('window.__holdOrder=true');root.get_by_text('Аптечка',exact=True).click()
  page.wait_for_function("typeof window.__releaseOrder==='function'")
  assert root.get_by_text('Отменить',exact=True).count()==0, 'unresolved order must not expose cancel control'
  assert root.get_by_text('Количество',exact=False).count()==0, 'unresolved order must not display blank amount'
  page.evaluate('window.__holdOrder=false;window.__releaseOrder()')
  root.get_by_text('Количество: 12',exact=True).wait_for()
  if snapshot:
   page.wait_for_timeout(450);root.screenshot(path=f'{snapshot}/order-{width}.png')
  root.get_by_text('Отменить',exact=True).click();assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.tablet.property.action'&&c[2]==='business.cancelOrder'&&c[3]===777)")
  page.evaluate("window.__orders=[];window.__products[0].isOrder=false;window.listernEvent('phoneBusinessUpdate')")
  root.get_by_text('Назад',exact=True).click()
  root.get_by_role('button',name='Статистика за месяц',exact=False).click()
  chart=root.locator('.apexcharts-title-text');chart.wait_for();assert 'Статистика' in chart.text_content()
  assert 'Proxima Nova' in chart.evaluate('e=>getComputedStyle(e).fontFamily'),chart.evaluate('e=>getComputedStyle(e).fontFamily')
  assert 'Regal Inter' in chart.evaluate('e=>getComputedStyle(e).fontFamily')
  cdp=page.context.new_cdp_session(page);cdp.send('DOM.enable');cdp.send('CSS.enable')
  root_id=cdp.send('DOM.getDocument')['root']['nodeId'];node=cdp.send('DOM.querySelector',{'nodeId':root_id,'selector':'.apexcharts-title-text'})['nodeId']
  fonts=cdp.send('CSS.getPlatformFontsForNode',{'nodeId':node})['fonts']
  assert any(f['glyphCount']>0 and 'inter' in f['familyName'].lower() for f in fonts),fonts
  root.get_by_text('Назад',exact=True).click()
  root.locator('.rp-profit b').wait_for()

  page.evaluate("window.__catalog={state:'error',scope:null,rows:[{type:1,isOwner:true,id:99}]}");back.click();root.get_by_text('Не удалось загрузить имущество',exact=False).wait_for();assert cards.count()==0
  page.evaluate("window.__catalog={state:'ready',scope:111,rows:[{type:1,isOwner:true,id:99}]}");root.get_by_role('button',name='Повторить',exact=True).click();root.get_by_text('Не удалось загрузить имущество',exact=False).wait_for();assert cards.count()==0
  page.evaluate("window.__catalog={state:'ready',scope:123,rows:[]}");root.get_by_role('button',name='Повторить',exact=True).click();root.get_by_text('У вас нет бизнеса.',exact=True).wait_for();assert cards.count()==0
  page.keyboard.press('Escape');root.wait_for(state='hidden')
  assert not errs,errs
  print(f'PASS {width}x{height}: real scoped property rows, filters, resident restrictions, exact business, actual SVG chart font, and distinct error/empty')
  page.close()
 browser.close()
