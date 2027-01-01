"""Actual CEF route and synthetic server data; no real server or player state."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
fixture={"bizId":18,"x":-70.15056,"y":-1760.3136,"z":28.41404,"address":"Davis Avenue","model":"coquette4","displayName":"Coquette D10","fuel":18,"maxFuel":60,"unitPrice":12,"stock":100,"cash":1000,"governmentLiters":0}
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator("#regal-fuel")
    def open_view(token,data):
        page.evaluate("([t,d])=>{window.FadeScreen(false,0);window.router.setHud();window.stationFuelQuote=t;window.stationFuelDisplay=d;window.__regalCalls=[];window.router.setView('PlayerGasStation')}",[token,data])
        root.wait_for(timeout=10000)
    def close_view():
        page.evaluate("window.router.setHud()");root.wait_for(state="detached",timeout=10000)
    a='a'*32; b='b'*32
    open_view(a,fixture)
    assert root.get_by_text("LTD Gasoline",exact=True).count()==1
    assert root.get_by_text("АЗС №18",exact=True).count()==1
    assert root.get_by_text("Davis Avenue",exact=True).count()==1
    assert root.get_by_text("Invetero Coquette D10",exact=True).count()==1
    page.wait_for_function("document.querySelector('#regal-fuel .fuel-car')?.naturalWidth>0")
    assert root.locator('.fuel-total').inner_text()=='$0'
    assert root.get_by_role('button',name='Заправить',exact=True).is_disabled()
    root.get_by_role('spinbutton',name='Количество литров').fill('25')
    assert root.locator('.fuel-total').inner_text()=='$300'
    page.evaluate('document.activeElement?.blur()')
    assert root.get_by_role('img',name='Топливо: 18 из 60 л').count()==1
    assert root.get_by_text('Топливо в баке',exact=True).count()==0
    assert root.get_by_text('18 / 60 л',exact=True).count()==0
    assert root.get_by_text('По карте',exact=True).count()==0 and root.get_by_text('Товары',exact=True).count()==0
    header=root.locator('.fuel-gauge h2').bounding_box();arc=root.locator('.fuel-arc').bounding_box();assert header['y']+header['height']<=arc['y']
    if os.environ.get('REGAL_STATION_FUEL_SNAPSHOT'):root.locator('.fuel-panel').screenshot(path=os.environ['REGAL_STATION_FUEL_SNAPSHOT'])
    page.set_viewport_size({"width":1280,"height":720})
    panel=root.locator('.fuel-panel').bounding_box();assert panel['x']>=0 and panel['x']+panel['width']<=1280 and panel['y']>=0 and panel['y']+panel['height']<=720
    if os.environ.get('REGAL_STATION_FUEL_SMALL_SNAPSHOT'):root.locator('.fuel-panel').screenshot(path=os.environ['REGAL_STATION_FUEL_SMALL_SNAPSHOT'])
    root.get_by_role('button',name='Заправить',exact=True).click()
    assert root.get_by_role('button',name='Запрос обрабатывается…').is_disabled()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='petrol')")==[['petrol',a,25]]
    close_view();open_view(b,{**fixture,"stock":7,"cash":36,"model":"unlisted_model","x":4000,"y":4000,"address":""})
    assert root.get_by_text('АЗС',exact=True).count()==1 and root.locator('.fuel-car').count()==0
    assert root.get_by_role('button',name='Полный бак',exact=True).is_disabled()
    assert root.get_by_role('button',name='10 л',exact=True).is_disabled()
    root.get_by_role('spinbutton',name='Количество литров').fill('99');assert root.locator('.fuel-total').inner_text()=='$36'; assert root.get_by_role('spinbutton',name='Количество литров').input_value()=='3'
    root.get_by_role('button',name='Закрыть',exact=True).click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='closePetrol')")==[['closePetrol',b]]
    close_view();open_view(a,{**fixture,"governmentLiters":5,"cash":0})
    assert root.get_by_role('button',name='Заправить',exact=True).is_disabled()
    root.get_by_role('button',name='За счёт организации · 5 л',exact=True).click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='petrol.gov')")==[['petrol.gov',a]]
    close_view();open_view(b,fixture)
    root.get_by_role('button',name='Полный бак',exact=True).click()
    assert root.locator('.fuel-total').inner_text()=='$504'
    root.get_by_role('button',name='Заправить',exact=True).click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='petrol.full')")==[['petrol.full',b]]
    close_view()
    print('PASS approved AZS CEF: real asset, quote, limit, exact amount/full/government/cancel, 1920 and 1280 layout')
    assert not errors,errors
    browser.close()
