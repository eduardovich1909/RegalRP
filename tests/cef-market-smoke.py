"""Actual compiled market and legacy shop, synthetic quotes only."""
import os,json
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
rows=[dict(Id=12,Name='Канистра',ItemId=2,Price='120$'),dict(Id=7,Name='Чипсы',ItemId=3,Price='30$'),dict(Id=20,Name='Сим-карта',ItemId=0,Price='170$'),dict(Id=21,Name='Лотерейный билет',ItemId=0,Price='500$'),dict(Id=31,Name='Товар без картинки',ItemId=99999,Price='10$')]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};""")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator('#regal-market')
    def open_view(catalog=rows,market=True):
        page.evaluate("()=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('BusinessMenu')}")
        page.wait_for_function("typeof window.smOpen==='function'")
        page.evaluate("([rows,market])=>{window.charStore.charMoney(85000);window.smOpen('Магазин','sm-icon-logo-shop','green',JSON.stringify(rows),0,market)}",[catalog,market])
        (root if market else page.locator('#shop')).wait_for(timeout=10000)
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    def close_view():page.evaluate("window.router.setHud()")
    def layout(w,h):
        for panel in root.locator('.market-toolbar,.market-grid,.market-side').all():
            b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=w+1 and b['y']>=0 and b['y']+b['height']<=h+1,b
    open_view()
    assert root.locator('.market-tile').count()==5
    assert root.locator('.market-account strong').inner_text()=='$ 85 000'
    page.wait_for_function("document.querySelector('#regal-market .market-thumb img')?.naturalWidth>0")
    assert root.locator('.market-side h2').inner_text()=='Канистра'
    assert root.locator('.market-bottom strong').inner_text()=='$ 120'
    root.locator('.market-grid').get_by_role('button',name='Чипсы $ 30').click()
    assert not calls('client.sm.marketBuy')
    root.locator('.market-buy').click()
    assert calls('client.sm.marketBuy')==[['client.sm.marketBuy',7]]
    root.get_by_role('button',name='Инструменты').click()
    root.get_by_role('textbox',name='Поиск товара').fill('КАН')
    assert root.locator('.market-grid .market-tile').count()==1
    assert root.locator('.market-side h2').inner_text()=='Канистра'
    page.wait_for_timeout(650)
    root.locator('.market-buy').click()
    assert calls('client.sm.marketBuy')[-1]==['client.sm.marketBuy',12]
    root.get_by_role('button',name='Все',exact=True).click()
    root.get_by_role('textbox',name='Поиск товара').fill('')
    root.locator('.market-grid').get_by_role('button',name='Сим-карта $ 170').click()
    page.wait_for_timeout(650)
    root.locator('.market-buy').click()
    assert calls('client.sm.marketBuy')[-1]==['client.sm.marketBuy',20]
    page.wait_for_timeout(650)
    assert root.locator('.market-buy').is_disabled()
    root.locator('.market-grid').get_by_role('button',name='Товар без картинки $ 10').click()
    assert root.locator('.market-detail-art img').count()==0 and root.locator('.market-detail-art svg').count()==1
    root.locator('.market-grid').get_by_role('button',name='Канистра $ 120').click()
    if os.environ.get('REGAL_MARKET_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_MARKET_SNAPSHOT'])
    layout(1920,1080);page.set_viewport_size({'width':1280,'height':720});layout(1280,720)
    root.get_by_role('textbox',name='Поиск товара').fill('несуществующий')
    assert root.locator('.market-grid .market-tile').count()==0 and root.locator('.market-buy').count()==0
    root.locator('.market-exit').click();assert calls('client.sm.exit')==[['client.sm.exit']]
    close_view();root.wait_for(state='detached')
    open_view([],True);assert root.locator('.market-buy').count()==0;close_view();root.wait_for(state='detached')
    open_view([rows[0]],False)
    assert root.count()==0
    page.locator('#shop li.block').click()
    assert calls('client.sm.click')==[['client.sm.click',12]]
    close_view();assert not errors,errors
    print('PASS actual 24/7 and legacy CEF: real asset, selection, exact price/index, search/filter, special one-use, empty and 1920/1280 layout')
    browser.close()
