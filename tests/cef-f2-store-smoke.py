"""Actual packaged F2 store, using synthetic read-only native catalog and recorded actions only."""
import os,re
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=os.environ.get('REGAL_STORE_SHOTS')
if shots:Path(shots).mkdir(parents=True,exist_ok=True)
def digits(text):return ''.join(re.findall(r'\d',text))
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(12000)
  errs=[];page.on('pageerror',lambda e:errs.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__storeScope=77;
  window.__packs=[{id:0,name:'Набор 0',price:499,list:['12 500$']},{id:1,name:'Набор 1',price:999,list:['25 000$']},{id:2,name:'Набор 2',price:2499,list:['60 000$']},{id:3,name:'Набор 3',price:4999,list:['120 000$']},{id:6,name:'Набор 6',price:9999,list:['275 000$']},{id:8,name:'Набор 8',price:19999,list:['450 000$']},{id:10,name:'Набор 10',price:49999,list:['500 000$']}];
  window.__vip=[{id:0,name:'Подписка',price:2499,img:'subscripte',class:'reborn',list:['15000$ каждый день']},{id:1,name:'Silver',price:1500,img:'silver',class:'bronze',list:['50$ прибавка']},{id:2,name:'Gold',price:3500,img:'gold',class:'silver',list:['70$ прибавка']}];
  window.__cases={shopList:[{title:'Стандартные',image:'keys_2',cases:[3,8]}],caseData:[{index:3,itemId:254,price:45,name:'Кейс 3',image:'keys_3',desc:'Описание',items:[]},{index:8,itemId:255,price:100,name:'Кейс 8',image:'keys_8',desc:'Описание',items:[{title:'Аптечка | предмет',image:'missing',color:'blue',itemId:1,data:''}]}]};
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='client.donate.f2.load'){const actor=args[1];window.listernEvent('donate.f2.result',window.__storeScope===actor?'ready':'error',actor,1);}if(args[0]==='client.sapper.view')setTimeout(()=>window.events.callEvent('cef.sapper.state',JSON.stringify({State:null})),15);if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;
  let res={'rpc.donate.getPack':JSON.stringify(window.__packs),'rpc.donate.vipLists':JSON.stringify(window.__vip),'rpc.donate.roulette.getList':JSON.stringify(window.__cases)}[req.name];if(req.name==='rpc.donate.roulette.getCase'){const arg=Array.isArray(req.args)?req.args[0]:req.args;res=JSON.stringify(window.__cases.caseData.find(c=>c.index===arg));}if(res!==undefined)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res})),0);},invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.accountStore.accountRedbucks(100000);window.accountStore.accountUnique('packages_6_0');window.accountStore.accountSubscribe(false);window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Магазин',exact=True).click();root=page.locator('.regal-f2-store');nav=page.get_by_role('navigation',name='Разделы магазина');nav.wait_for();assert root.locator('.regal-store-top nav').count()==0
  assert page.locator('.regal-character-shell').count()==1 and page.locator('.box-inventory').count()==0
  assert root.get_by_text('Пополнение RC',exact=True).count()==0
  balance=root.get_by_role('button',name='Баланс Regal Coins')
  assert digits(balance.inner_text())=='100000' and 'RC' in balance.inner_text()
  assert balance.locator('img[data-currency-icon=coin]').count()==1, "balance must display the actual Platinum coin"
  assert balance.locator('img[data-currency-icon=coin]').evaluate("e=>e.getBoundingClientRect().width>=16&&e.complete&&e.naturalWidth===512&&e.src.includes('platinum-coin.png')")

  assert root.locator('.regal-store-loading').count()==0, 'prewarmed entry renders catalog rather than a loader'
  assert 'inventoryItems/items/250.png' in root.locator('.regal-store-tiles button').filter(has_text='Кейсы').locator('img').get_attribute('src')
  offer=root.locator('.regal-store-unique');offer.get_by_text('Набор 6',exact=True).wait_for();assert digits(offer.locator('button').inner_text())=='6999'
  if shots:root.screenshot(path=f'{shots}/overview-{width}.png')
  offer.locator('button').click();popup=page.locator('#newdonate__popup');popup.get_by_text('Набор 6',exact=True).wait_for();assert digits(popup.locator('.newdonate__button-text').inner_text())=='6999'
  if shots:
   page.wait_for_function("getComputedStyle(document.querySelector('#newdonate__popup')).opacity==='1'");popup.screenshot(path=f'{shots}/package-popup-{width}.png')
  page.evaluate("window.listernEvent('donate.f2.escape')");popup.wait_for(state='hidden');assert page.locator('.regal-character-shell').count()==1
  nav.get_by_role('button',name='Наборы',exact=True).click();card=root.locator('.donatelist-element').filter(has_text='Набор 6');card.wait_for();assert digits(card.locator('.newdonate__button-text').inner_text())=='6999';assert card.locator('.newdonate__button-text').evaluate("e=>getComputedStyle(e).whiteSpace==='nowrap'")
  other=root.locator('.donatelist-element').filter(has_text='Набор 3');assert digits(other.locator('.newdonate__button-text').inner_text())=='4999'
  assert root.evaluate('e=>e.scrollWidth<=e.clientWidth+2'), 'pack page horizontal overflow'
  if shots:root.screenshot(path=f'{shots}/packages-{width}.png')
  card.locator('.newdonate__button_small').click();popup.get_by_text('Набор 6',exact=True).wait_for();popup.locator('.newdonate__button_small').click();assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.donate.buy.set'&&c[1]===6).length")==1;popup.wait_for(state='hidden')
  nav.get_by_role('button',name='Подписки и VIP',exact=True).click();sub=root.locator('.newdonate__premium-element').filter(has_text='Подписка');sub.wait_for();assert digits(sub.locator('.newdonate__button-text').inner_text())=='2499';assert sub.evaluate("e=>e.querySelector('.newdonate__premium-title').getBoundingClientRect().top-e.querySelector('.star-img').getBoundingClientRect().bottom<35");sub.locator('.newdonate__button_small').click();popup.get_by_text('Подписка',exact=True).wait_for();assert digits(popup.locator('.newdonate__button-text').inner_text())=='2499'
  assert not page.evaluate("window.__regalCalls.some(c=>c[0]==='client.donate.buy.premium')")
  popup.locator('.newdonate__button_small').click();assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.donate.buy.premium'&&c[1]===0).length") ==1; popup.wait_for(state='hidden')
  if shots:root.screenshot(path=f'{shots}/premium-{width}.png')
  nav.get_by_role('button',name='Обзор',exact=True).click();page.evaluate("window.accountStore.accountUnique('cases_8_0')");offer.get_by_text('Кейс 8',exact=True).wait_for();assert offer.locator('.star-img .regal-case-illustration[data-theme=exotic]').count()==1 and offer.locator('.star-img .regal-cover-art').count()==1;offer.locator('button').click();case=root.locator('#newdonate__roulette');case.wait_for();assert 'inventoryItems/items/1.png' in case.locator('.roulette-element__img').get_attribute('style');assert digits(case.locator('.newdonate__button-text').inner_text())=='70';case.get_by_role('button',name='2',exact=True).click();assert digits(case.locator('.newdonate__button-text').inner_text())=='140'
  nav.get_by_role('button',name='Услуги',exact=True).click();root.locator('.regal-service-card').first.wait_for();assert root.get_by_text('Игра сапер',exact=True).count()==0
  assert root.locator('.regal-service-card').count()==6
  root.get_by_role('button',name='Основное',exact=True).click();assert root.locator('.regal-service-card').count()==1
  root.get_by_role('button',name='Персонаж',exact=True).click();assert root.locator('.regal-service-card').count()==5
  root.locator('.regal-service-card').filter(has_text='Снятие варна').get_by_role('button').click();popup.get_by_role('dialog',name='Снятие варна').wait_for();box=popup.get_by_role('dialog',name='Снятие варна').bounding_box();assert abs(box['x']+box['width']/2-width/2)<3 and abs(box['y']+box['height']/2-height/2)<3,box;assert not page.locator('.regal-character-close').is_visible();assert '1000' in digits(popup.locator('.regal-purchase-confirm').inner_text())
  page.evaluate("window.listernEvent('donate.f2.escape')");popup.wait_for(state='hidden')
  root.locator('.regal-service-card').filter(has_text='Покупка SIM').get_by_role('button').click();popup.get_by_role('dialog',name='Номер для телефона').wait_for();assert popup.locator('.regal-purchase-confirm').is_disabled();popup.get_by_role('textbox',name='Номер для телефона').fill('0420');assert popup.locator('.regal-purchase-confirm').is_disabled();popup.get_by_role('textbox',name='Номер для телефона').fill('420');assert digits(popup.locator('.regal-purchase-confirm').inner_text())=='35000';page.evaluate("window.listernEvent('donate.f2.escape')");popup.wait_for(state='hidden')
  root.locator('.regal-service-card').filter(has_text='Покупка номера').get_by_role('button').click();popup.get_by_role('dialog',name='Номер для транспорта').wait_for();assert popup.locator('.regal-purchase-confirm').is_disabled();popup.get_by_role('textbox',name='Номер для транспорта').fill('A123B');assert digits(popup.locator('.regal-purchase-confirm').inner_text())=='500000';page.evaluate("window.listernEvent('donate.f2.escape')");popup.wait_for(state='hidden')
  page.get_by_role('button',name='Мини-игры',exact=True).click();page.locator('.regal-minigames-entry').click();page.locator('#sapper').wait_for();assert page.locator('.regal-character-shell').count()==1;page.locator('#sapper').get_by_role('button',name='Выйти').click();page.locator('.regal-minigames-entry').wait_for()
  page.get_by_role('button',name='Магазин',exact=True).click();nav.wait_for()
  nav.get_by_role('button',name='Наборы',exact=True).click();card=root.locator('.donatelist-element').filter(has_text='Набор 3');card.wait_for()
  page.evaluate("window.__packs.find(x=>x.id===3).price=7777;window.listernEvent('donate.f2.result','ready',77,2)");page.wait_for_function("[...document.querySelectorAll('.donatelist-element')].some(e=>e.textContent.includes('Набор 3')&&e.querySelector('.newdonate__button-text').textContent.replace(/\\D/g,'')==='7777')")
  page.evaluate("window.charStore.charUUID(88)");root.get_by_text('Не удалось загрузить магазин',exact=True).wait_for();assert root.locator('.regal-store-top').count()==0
  page.evaluate("window.__storeScope=88");root.get_by_role('button',name='Повторить',exact=True).click();nav.wait_for();page.get_by_role('button',name='Персонаж',exact=True).click();root.wait_for(state='detached')
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.donate.f2.cancel')")
  assert not page.evaluate("window.__regalCalls.some(c=>['client.roullete.buy','client.sapper.bet'].includes(c[0]))")
  assert not errs,errs
  print(f'PASS {width}x{height}: F2 Store, exact sparse offers and configured subscription price, popup, case target, Sapper back, actor scope, no unintended purchases')
  page.close()
 browser.close()
