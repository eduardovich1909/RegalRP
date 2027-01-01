"""Actual HouseBuy CEF, synthetic offers and no real purchases."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator('#regal-house-buy')
    def open_view(payload):
        page.evaluate("d=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('HouseBuy',d)}",payload)
        root.wait_for(timeout=10000)
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    rows=dict(id=1000,type=4,cars=4,tax=62,price=240000)
    open_view(rows)
    assert 'Дом №1000' in root.inner_text() and 'Комфорт+' in root.inner_text()
    assert '$ 240 000' in root.inner_text() and '$ 62' in root.inner_text()
    assert root.evaluate("e=>getComputedStyle(e).backgroundColor")=='rgba(0, 0, 0, 0)'
    if os.environ.get('REGAL_HOUSE_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_HOUSE_SNAPSHOT'])
    root.get_by_role('button',name='Купить дом',exact=False).click()
    page.keyboard.press('Enter')
    assert calls('client.houseinfo.action')==[['client.houseinfo.action','buy']]
    page.evaluate('window.router.setHud()');root.wait_for(state='detached')
    open_view(dict(id=1000,type=4,cars=4,owner='Artem_Hayes',door=True))
    assert 'Artem Hayes' in root.inner_text() and 'Закрыты' in root.inner_text()
    assert root.get_by_role('button',name='Купить дом',exact=False).count()==0
    page.keyboard.press('Enter');page.keyboard.press('e');assert calls('client.houseinfo.action')==[]
    page.keyboard.press('Escape');assert calls('client.houseinfo.close')==[['client.houseinfo.close']]
    page.evaluate('window.router.setHud()');root.wait_for(state='detached')
    open_view(__import__('json').dumps(rows))
    root.get_by_role('button',name='Посмотреть интерьер',exact=False).click()
    assert calls('client.houseinfo.action')==[['client.houseinfo.action','int']]
    for w,h in [(1920,1080),(1280,720),(800,600)]:
        page.set_viewport_size({'width':w,'height':h})
        b=root.locator('.house-buy-panel').bounding_box();assert b and b['x']>=0 and b['y']>=0 and b['x']+b['width']<=w+1 and b['y']+b['height']<=h+1,b
    page.evaluate('window.router.setHud()');root.wait_for(state='detached')
    open_view('not-json')
    assert root.get_by_role('button',name='Купить дом',exact=False).count()==0
    assert not errors,errors
    print('PASS HouseBuy: compact transparent overlay, exact quote, owner-only data and no double action, interior, escape, invalid payload')
    browser.close()
