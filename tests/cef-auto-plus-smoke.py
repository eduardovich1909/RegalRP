"""Exercise the actual phone app with a mocked RAGE RPC bridge; no GTA needed."""
import os,json
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8894/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 page=browser.new_page(viewport={'width':1920,'height':1080})
 errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
 page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
 page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
 const rows=[
 {sqlId:1,model:'bati2',number:'BA123',category:'personal',header:'Личный',status:'occupied',canLocate:true,isCreate:true,isCarGarage:false,place:2,sell:12000},
 {sqlId:2,model:'sanchez',number:'RA321',category:'homeowner',header:'Домовладельца',status:'garage',canLocate:true,isCreate:true,isCarGarage:true,place:1,sell:null},
 {model:'faggio',number:'RENT1',category:'rent',header:'Аренда',status:'road',canLocate:true,isRent:true,isJob:false,date:'2026-12-30T00:00:00Z',rentPrice:150},
 {sqlId:3,model:'unknown_model',number:'Z900',category:'resident',header:'Подселённого',status:'pending',canLocate:false,isCreate:false,isCarGarage:false,place:3,sell:null},
 {organizationId:71,model:'bmwm5',number:'FAM007',category:'family',status:'road',canLocate:true,canDeliver:false},
 {sqlId:4,model:'vati_unknown',number:'KEY007',category:'key',status:'road',canLocate:true,canDeliver:false,isCreate:true,sell:null}];
 window.__autoPlusSnapshot={state:'ready',cars:rows,scope:123,capacity:{garageCapacity:6,garageOccupied:2},inGarage:false,revision:1,refreshing:false,expiresAt:Date.now()+60000};
 window.regalAutoPlusSnapshot=window.__autoPlusSnapshot;
 window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
 window.__regalCalls.push(args);
 if(['client.phone.cars.load','client.phone.cars.detail','client.phone.cars.refresh'].includes(args[0]))setTimeout(()=>window.listernEvent('phoneCarsLoad'),5);
 if(args[0]!=='__rpc:process')return;
 const req=JSON.parse(args[1]);if(!req.req)return;
 const mock={ 'rpc.phone.isCall':false,'rpc.phone.cars.catalogData':JSON.stringify(window.__autoPlusSnapshot),
 'rpc.phone.cars.getCarsList':JSON.stringify(rows),'rpc.phone.cars.inGarage':false,'rpc.phone.cars.filterData':JSON.stringify(rows.map(r=>r.header)) };
 if(Object.hasOwn(mock,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:mock[req.name]})),0);
 },invoke:()=>{}};""")
 page.goto(URL,wait_until='domcontentloaded',timeout=60000)
 page.wait_for_function("typeof window.router==='object'")
 # Optional fixture is captured from the actual native HUD bridge, not a
 # fabricated charUUID setter in CEF. Opening Auto Plus first must work.
 bootstrap=os.environ.get('REGAL_CHARACTER_BOOTSTRAP_FIXTURE')
 initial_bootstrap=bool(bootstrap)
 if bootstrap:
  page.evaluate("window.__autoPlusSnapshot.scope=701")
  for script in json.loads(Path(bootstrap).read_text()):page.evaluate(script)
 def open_phone():
  global initial_bootstrap
  if initial_bootstrap:
   initial_bootstrap=False
   page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudNewPhone(true)")
  else:
   page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(window.__autoPlusSnapshot.scope||123);window.hudStore.isHudNewPhone(true)")
  page.locator('#newphone').get_by_role('button',name='Разблокировать телефон',exact=True).click(timeout=10000)
  page.locator('#newphone').get_by_role('button',name='Транспорт',exact=True).click(timeout=10000)
 def close_phone():
  page.evaluate("window.hudStore.isHudNewPhone(false)")
  page.locator('#newphone').wait_for(state='detached',timeout=10000)
 open_phone()
 root=page.locator('#regal-auto-plus');root.wait_for(timeout=10000)
 cards=root.locator('.ap-card');cards.first.wait_for();assert cards.count()==6
 assert root.get_by_text('Загрузка транспорта…',exact=True).count()==0
 tabs=root.locator('.ap-filters button')
 assert tabs.count()==6
 assert tabs.locator('svg[viewBox="0 0 24 24"]').count()==6, 'each category must have a semantic vector icon'
 assert tabs.locator('svg[aria-hidden="true"]').count()==6
 assert [tabs.nth(i).get_attribute('aria-label') for i in range(6)]==['Все','Избранное','Личные','Аренда','Семейные','Доступ по ключу']
 assert len(set(tabs.locator('svg').evaluate_all("(nodes)=>nodes.map(n=>n.innerHTML)")))==6
 assert tabs.nth(0).get_attribute('aria-pressed')=='true'
 assert root.locator('.ap-refresh').count()==0
 assert root.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
 assert cards.first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(28, 28, 30)'
 assert cards.first.locator('.ap-plate').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(236, 236, 239)'
 assert '2 из 6' in root.locator('.ap-capacity').inner_text()
 assert cards.nth(0).get_by_text('Bati 801RR',exact=True).count()==1
 assert cards.nth(0).get_by_text('Транспорт занят',exact=True).count()==1
 assert cards.nth(3).get_by_text('Нет изображения',exact=True).count()==1
 page.wait_for_function("Array.from(document.querySelectorAll('#regal-auto-plus .ap-photo')).length===3 && Array.from(document.querySelectorAll('#regal-auto-plus .ap-photo')).every(i=>i.complete&&i.naturalWidth>0)")
 if os.environ.get('REGAL_AUTO_PLUS_SNAPSHOT'):
  page.locator('#newphone .newphone__image').screenshot(path=os.environ['REGAL_AUTO_PLUS_SNAPSHOT'])
 root.get_by_role('button',name='Аренда',exact=True).click();assert cards.count()==1
 root.get_by_role('button',name='Все',exact=True).click();assert cards.count()==6
 search=root.get_by_role('searchbox',name='Поиск транспорта');search.fill('ra321');assert cards.count()==1
 search.fill('Bati 801RR');assert cards.count()==1;search.fill('')
 root.get_by_role('button',name='Семейные',exact=True).click();assert cards.count()==1
 assert cards.first.get_by_text('RL',exact=True).count()==1
 root.get_by_role('button',name='Транспорт FAM007',exact=True).click()
 family=root.locator('.ap-details');family.wait_for()
 assert family.get_by_text('RL',exact=True).count()==1
 assert family.get_by_role('button',name='Доставить на парковку',exact=True).count()==0
 assert family.get_by_text('Продать',exact=False).count()==0 and family.get_by_text('Сменить замки',exact=False).count()==0
 assert family.get_by_text('—',exact=True).count()==2
 page.evaluate("window.__regalCalls=[]");family.get_by_role('button',name='Построить маршрут',exact=True).click()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.cars.action')")==[['client.phone.cars.action','family:71:FAM007','gps',1]]
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.vehicle.action').length")==0
 family.get_by_role('button',name='Назад к списку',exact=True).click()
 root.get_by_role('button',name='Доступ по ключу',exact=True).click();assert cards.count()==1
 root.get_by_role('button',name='Транспорт KEY007',exact=True).click();key_detail=root.locator('.ap-details')
 assert key_detail.get_by_text('RL',exact=True).count()==0
 assert key_detail.get_by_role('button',name='Доставить на парковку',exact=True).count()==0
 assert key_detail.get_by_text('Продать',exact=False).count()==0 and key_detail.get_by_text('Сменить замки',exact=False).count()==0
 page.wait_for_timeout(1100);page.evaluate("window.__regalCalls=[]");key_detail.get_by_role('button',name='Построить маршрут',exact=True).click()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.cars.action')")==[['client.phone.cars.action','car:4','gps',1]]
 key_detail.get_by_role('button',name='Назад к списку',exact=True).click();root.get_by_role('button',name='Все',exact=True).click()
 page.wait_for_timeout(1100)
 root.get_by_role('button',name='В избранное: BA123',exact=True).click()
 root.get_by_role('button',name='Избранное',exact=True).click();assert cards.count()==1
 root.get_by_role('button',name='Все',exact=True).click()
 root.get_by_role('button',name='Транспорт BA123',exact=True).click()
 detail=root.locator('.ap-details');detail.wait_for(); page.evaluate("window.__regalCalls=[]")
 detail.get_by_role('button',name='Построить маршрут',exact=True).click()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.cars.action')")==[['client.phone.cars.action','car:1','gps',1]]
 page.wait_for_timeout(1100)
 detail.get_by_role('button',name='Доставить на парковку',exact=True).click()
 assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.cars.action')")==[['client.phone.cars.action','car:1','gps',1],['client.phone.cars.action','car:1','deliver',1]]
 assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.close')") # native closes only after fresh accepted metadata
 # Phone close is requested through the mocked RAGE bridge; back navigation remains testable in this mock.
 detail.get_by_role('button',name='Назад к списку',exact=True).click();assert cards.count()==6
 print('PASS actual phone route, photos, true status, search, categories, favorite and guarded GPS bridge')
 close_phone();open_phone();root.get_by_role('button',name='Избранное',exact=True).click();assert cards.count()==1
 close_phone();page.evaluate("window.__autoPlusSnapshot.scope=222")
 open_phone();root.get_by_role('button',name='Избранное',exact=True).click();assert cards.count()==0
 assert root.get_by_text('Нет подходящего транспорта',exact=True).count()==1
 # A stale snapshot after a character swap must not reveal the former
 # character's plates, even when its transport response was otherwise valid.
 page.evaluate("window.charStore.charUUID(333);window.listernEvent('phoneCarsLoad')")
 root.get_by_text('Не удалось загрузить транспорт',exact=True).wait_for();assert cards.count()==0
 close_phone();page.evaluate("window.__autoPlusSnapshot={state:'error',cars:[],scope:null,capacity:null,inGarage:false}")
 open_phone();root.get_by_text('Не удалось загрузить транспорт',exact=True).wait_for();assert root.get_by_text('Не удалось загрузить транспорт',exact=True).count()==1;assert cards.count()==0
 print('PASS favorite per character and explicit empty/error, no ghost rows')
 assert not errors,errors
 browser.close()
