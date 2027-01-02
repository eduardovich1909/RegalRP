"""Actual packaged paid SIM modal; synthetic server quote/status only, no purchases."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});errs=[];page.on('pageerror',lambda e:errs.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__calls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__calls.push(args);if(args[0]==='client.donate.f2.load')window.listernEvent('donate.f2.result','ready',args[1],1);if(args[0]==='__rpc:process'){let req=JSON.parse(args[1]);if(req.req)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:'[]'})),0);}},invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.charStore.charSim(3456789);window.accountStore.accountRedbucks(20000);window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Магазин',exact=True).click();page.get_by_role('navigation',name='Разделы магазина').get_by_role('button',name='Услуги').click()
  page.locator('.regal-service-card').filter(has_text='Покупка SIM').get_by_role('button').click()
  popup=page.get_by_role('dialog',name='Смена номера телефона');popup.wait_for()
  text=popup.get_by_role('textbox',name='Новый номер телефона');ask=popup.get_by_role('button',name='Проверить номер и стоимость')
  assert ask.is_disabled()
  text.fill('012');assert ask.is_disabled()
  text.fill('1234567');assert ask.is_enabled();ask.click()
  q=page.evaluate("window.__calls.filter(x=>x[0]==='client.regal.simChange.quote').at(-1)");assert q[2:]==[77,'1234567'],q
  wrong=dict(modal='wrong',actor=77,state='available',request=41,number=1234567,price=500)
  page.evaluate("q=>window.listernEvent('regal.simChange.state',JSON.stringify(q))",wrong);assert popup.get_by_role('button',name='Подтвердить за 500 RB').count()==0
  exact={**wrong,'modal':q[1]};page.evaluate("q=>window.listernEvent('regal.simChange.state',JSON.stringify(q))",exact)
  button=popup.get_by_role('button',name='Подтвердить за 500 RB');button.wait_for();box=popup.bounding_box();assert abs(box['x']+box['width']/2-width/2)<3 and abs(box['y']+box['height']/2-height/2)<3,box;assert not page.locator('.regal-character-close').is_visible(),'underlying ESC must be hidden';assert page.locator('.regal-store-popup-close').is_visible();assert not page.evaluate("window.__calls.some(x=>x[0]==='client.regal.simChange.confirm')")
  button.click();assert page.evaluate("window.__calls.filter(x=>x[0]==='client.regal.simChange.confirm').at(-1)")==['client.regal.simChange.confirm',q[1],77,41,1234567]
  page.evaluate("q=>window.listernEvent('regal.simChange.state',JSON.stringify(q))",{**exact,'state':'uncertain'})
  popup.get_by_text('Результат оплаты неизвестен',exact=False).wait_for();assert text.is_disabled()
  page.evaluate("window.listernEvent('donate.f2.escape')");popup.wait_for(state='hidden')
  assert page.evaluate("window.__calls.some(x=>x[0]==='client.regal.simChange.modal'&&x[3]===false)")
  assert not page.evaluate("window.__calls.some(x=>x[0]==='client.donate.buySim')")
  assert not errs,errs
  print(f'PASS {width}x{height}: paid SIM actual modal, quote/price correlation, explicit confirm, uncertain state and ESC')
  page.close()
 browser.close()
