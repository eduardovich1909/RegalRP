"""Actual compiled LS Customs UI with synthetic native event payloads, no GTA settlement."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
cats=[dict(category=k,title=t) for k,t in [
    ('Engine','Двигатель'),('Turbo','Турбо'),('Transmission','Коробка передач'),('Suspension','Подвеска'),('Brakes','Тормоза'),
    ('Spoiler','Спойлер'),('FrontWheels','Колёса'),('Color1','Основной цвет'),('Horn','Клаксон')]]
rows=[dict(index=-1,name='Стандартные',price=1250),dict(index=1,name='Спортивные',price=2500),dict(index=2,name='Гоночные',price=5000)]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator("#lscustoms")
    def emit(name,*args):
        page.evaluate("([name,args])=>window.events.callEvent(name,...args)",[name,list(args)])
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    def open_view(catalog=cats,model="Zentorno"):
        page.evaluate("()=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('VehicleLsCustom')}")
        root.wait_for(timeout=10000)
        page.evaluate("window.charStore.charMoney(85000)")
        emit("cef.custom.model",model);emit("cef.custom.categories",catalog)
    def close_view():
        page.evaluate("window.router.setHud()");root.wait_for(state="detached",timeout=10000)
    open_view()
    assert root.locator('.tuning-model').inner_text().endswith("Zentorno")
    assert root.locator('.tuning-header').get_by_text('$ 85 000').count()==1
    assert root.locator('.tuning-groups button').count()==4
    assert root.locator('.tuning-parts button').count()==5
    root.locator('.tuning-parts').get_by_role('button',name='Тормоза').click()
    assert calls('client.custom.category')==[['client.custom.category','Brakes']]
    emit('cef.custom.lists',rows+[dict(index=99,name='invalid',price=None)])
    emit('cef.custom.vehicleMaxStats',100,100,100,100)
    emit('cef.custom.vehicleStats',82,67,72,74)
    assert root.locator('.tuning-options button').count()==3
    assert root.locator('.tuning-install').is_disabled()
    root.locator('.tuning-options').get_by_role('button',name='Спортивные $ 2 500').click()
    assert calls('client.custom.item')==[['client.custom.item',1]] and not calls('client.custom.buy')
    assert root.locator('.tuning-purchase strong').inner_text()=='$ 2 500'
    if os.environ.get('REGAL_TUNING_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_TUNING_SNAPSHOT'])
    root.locator('.tuning-install').click()
    assert calls('client.custom.buy')==[['client.custom.buy']]
    emit('cef.custom.purchasePending',True)
    assert root.locator('.tuning-install').is_disabled() and root.locator('.tuning-exit').is_disabled()
    emit('cef.custom.purchasePending',False)
    root.locator('.tuning-groups').get_by_role('button',name='Внешний вид').click()
    assert calls('client.custom.category')[-1]==['client.custom.category','back']
    emit('cef.custom.categories',cats)
    root.locator('.tuning-parts').get_by_role('button',name='Колёса').click()
    emit('cef.custom.categories',[dict(category='back',title='Назад'),dict(category=0,title='Спорт')])
    root.locator('.tuning-parts').get_by_role('button',name='Спорт').click()
    assert calls('client.custom.category')[-1]==['client.custom.category',0]
    emit('cef.custom.lists',[dict(index=0,name='Диски',price=3000)])
    emit('cef.custom.color',True,1)
    root.locator('.tuning-color .swatch').first.click()
    assert calls('client.custom.coloritem')[-1]==['client.custom.coloritem',0]
    root.locator('.tuning-parts').get_by_role('button',name='Назад').click()
    emit('cef.custom.categories',cats)
    assert root.locator('.tuning-parts').get_by_role('button',name='Колёса').count()==1
    root.locator('.tuning-parts').get_by_role('button',name='Основной цвет').click()
    emit('cef.custom.color',True,0);emit('cef.custom.lists',[dict(index=0,name='Покрасить',price=1200)])
    root.locator('.tuning-options').get_by_role('button',name='Покрасить $ 1 200').click()
    assert root.locator('.tuning-purchase strong').inner_text()=='$ 1 200'
    page.set_viewport_size({"width":1280,"height":720})
    for panel in root.locator('.tuning-groups,.tuning-details,.tuning-purchase,.tuning-parts,.tuning-header').all():
        b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=1281 and b['y']>=0 and b['y']+b['height']<=721,b
    root.locator('.tuning-exit').click()
    assert calls('client.custom.exit')==[['client.custom.exit']]
    close_view();open_view([],model='unlisted_model')
    assert root.locator('.tuning-groups button').count()==0 and root.locator('.tuning-install').count()==0
    assert root.locator('.tuning-model img').count()==0
    close_view();assert not errors,errors
    print('PASS actual CEF LS Customs: groups, price, explicit preview/purchase, pending, nested wheels/color, close, 1920/1280, empty catalog')
    browser.close()
