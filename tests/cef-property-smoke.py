"""Actual packaged property app; scoped server/native fixtures, no real money or GTA."""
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
  window.__house={id:128,scope:123,isOwner:false,price:850000};window.__biz={id:94,scope:123,cash:248500,pribil:25000,zatratq:6750,sellPrice:1200000};
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);
    if(args[0]==='client.phone.loadProperty')setTimeout(()=>window.listernEvent('phoneMainPropertyLoad'),10);
    if(args[0]==='client.phone.house.load')setTimeout(()=>window.listernEvent('phoneHouseInit'),10);
    if(args[0]==='client.phone.business.load')setTimeout(()=>window.listernEvent('phoneBusinessInit'),10);
    if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;
    const mock={'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]','rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18}),'rpc.phone.getWeather':'[]','rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false}),
    'rpc.phone.propertyCatalog':JSON.stringify(window.__catalog),'rpc.phone.house.houseData':JSON.stringify(window.__house),'rpc.phone.house.getStats':'["leavehouse"]','rpc.phone.house.residentsData':'{}',
    'rpc.phone.business.getStats':JSON.stringify(window.__biz),'rpc.phone.business.getOrders':'[]','rpc.phone.business.getProducts':'[]'};
    if(Object.hasOwn(mock,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:mock[req.name]})),0);
  },invoke:()=>{}};""")
  page.goto(URL,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(123);window.hudStore.isHudNewPhone(true)")
  phone=page.locator('#newphone');phone.get_by_role('button',name='Разблокировать телефон',exact=True).click();phone.get_by_role('button',name='Имущество',exact=True).click()
  root=phone.locator('#regal-property');cards=root.locator('.rp-item');cards.first.wait_for();assert cards.count()==3
  assert cards.first.get_by_text('Подселённый',exact=True).count()==1
  assert root.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
  assert cards.first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(28, 28, 30)'
  if snapshot:phone.locator('.newphone__image').screenshot(path=f'{snapshot}/list-{width}.png')
  root.get_by_role('button',name='Дома',exact=True).click();assert cards.count()==1
  cards.first.click();root.get_by_text('Гос. стоимость',exact=True).wait_for();assert root.get_by_text('Подселённый',exact=True).count()==1
  assert root.get_by_role('button',name='Выселиться',exact=True).count()==1
  assert root.get_by_text('Продать за',exact=False).count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.phone.house.load'&&c[1]===128)")
  if snapshot:phone.locator('.newphone__image').screenshot(path=f'{snapshot}/house-{width}.png')
  back=root.get_by_role('button',name='Назад к имуществу',exact=True);back.click();cards.first.wait_for()
  root.get_by_role('button',name='Бизнес',exact=True).click();assert cards.count()==2
  cards.last.click();root.get_by_text('Прибыль сегодня',exact=True).wait_for()
  assert '18' in root.locator('.rp-profit b').inner_text() and '250' in root.locator('.rp-profit b').inner_text()
  assert root.locator('.rp-profit b').evaluate('e=>getComputedStyle(e).whiteSpace')=='nowrap'
  assert root.get_by_role('button',name='Активные заказы',exact=True).count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.phone.business.load'&&c[1]===94)")
  if snapshot:phone.locator('.newphone__image').screenshot(path=f'{snapshot}/business-{width}.png')
  page.evaluate("window.__catalog={state:'error',scope:null,rows:[{type:1,isOwner:true,id:99}]}");back.click();root.get_by_text('Не удалось загрузить имущество',exact=True).wait_for();assert cards.count()==0
  page.evaluate("window.__catalog={state:'ready',scope:111,rows:[{type:1,isOwner:true,id:99}]}");root.get_by_role('button',name='Повторить',exact=True).click();root.get_by_text('Не удалось загрузить имущество',exact=True).wait_for();assert cards.count()==0
  page.evaluate("window.__catalog={state:'ready',scope:123,rows:[]}");root.get_by_role('button',name='Повторить',exact=True).click();root.get_by_text('Имущества нет',exact=True).wait_for();assert cards.count()==0
  assert not errs,errs
  print(f'PASS {width}x{height}: real scoped property rows, filters, resident restrictions, exact business and distinct error/empty')
  page.close()
 browser.close()
