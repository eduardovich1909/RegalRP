"""Actual compiled CEF Burger Shot menu, synthetic quotes only."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
rows=[dict(Id=58,Name='Бургер',ItemId=6,Price='50$'),dict(Id=21,Name='Хот-Дог',ItemId=7,Price='60$'),dict(Id=73,Name='Сэндвич',ItemId=8,Price='70$'),dict(Id=11,Name='eCola',ItemId=9,Price='20$'),dict(Id=12,Name='Sprunk',ItemId=10,Price='20$')]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator('#regal-burger')
    def open_view(catalog):
        page.evaluate("()=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('BusinessMenu')}")
        page.wait_for_function("typeof window.smOpen==='function'")
        page.evaluate("rows=>{window.charStore.charMoney(85000);window.smOpen('Магазин','sm-icon-logo-shop','green',JSON.stringify(rows),0,true,true)}",catalog)
        root.wait_for(timeout=10000)
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    def close_view():page.evaluate('window.router.setHud()');root.wait_for(state='detached')
    def layout(w,h):
        for panel in root.locator('.burger-grid,.burger-side').all():
            b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=w+1 and b['y']>=0 and b['y']+b['height']<=h+1,b
    open_view(rows)
    assert root.locator('.burger-tile').count()==5
    assert root.locator('.burger-account strong').inner_text()=='$ 85 000'
    page.wait_for_function("document.querySelector('#regal-burger .burger-thumb img')?.naturalWidth>0")
    assert root.locator('.burger-side h2').inner_text()=='Бургер'
    assert root.locator('.burger-bottom strong').inner_text()=='$ 50'
    assert root.locator('.burger-side p').inner_text()
    if os.environ.get('REGAL_BURGER_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_BURGER_SNAPSHOT'])
    root.locator('.burger-tile').nth(3).click()
    assert root.locator('.burger-side h2').inner_text()=='eCola'
    assert root.locator('.burger-bottom strong').inner_text()=='$ 20'
    assert not calls('client.sm.marketBuy')
    root.locator('.burger-buy').click()
    assert calls('client.sm.marketBuy')==[['client.sm.marketBuy',11]]
    assert root.locator('.burger-buy').is_disabled()
    layout(1920,1080);page.set_viewport_size({'width':1280,'height':720});layout(1280,720)
    root.locator('.burger-exit').click();assert calls('client.sm.exit')==[['client.sm.exit']]
    close_view();open_view(rows+[dict(Id=1,Name='Пицца',ItemId=5,Price='89$')])
    assert root.locator('.burger-tile').count()==6
    root.locator('.burger-tile').last.click();assert root.locator('.burger-side h2').inner_text()=='Пицца'
    assert root.locator('.burger-bottom strong').inner_text()=='$ 89'
    page.keyboard.press('Escape');assert calls('client.sm.exit')==[['client.sm.exit']]
    close_view();open_view([]);assert root.locator('.burger-buy').count()==0
    close_view();assert not errors,errors
    print('PASS actual Burger Shot CEF: 5/6 live quotes, exact price/index, assets, empty, ESC and 1920/1280 layout')
    browser.close()
