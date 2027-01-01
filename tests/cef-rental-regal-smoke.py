"""Approved rental layout and real model-speed projection; synthetic quotes only."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
rows=[dict(Id=8,Model='Faggio',Price=180,IsJob=False,Prices=[180*h for h in range(1,9)],MaxSpeedKmh=102),dict(Id=9,Model='Sanchez',Price=400,IsJob=False,Prices=[400*h for h in range(1,9)],MaxSpeedKmh=142),dict(Id=95,Model='mower',Price=0,IsJob=True,Prices=[0],MaxSpeedKmh=None)]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator('#arenda-page')
    def open_view(catalog):
        page.evaluate("rows=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.charStore.charMoney(85000);window.router.setView('PlayerRentCar',rows)}",catalog)
        root.wait_for(timeout=10000)
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    open_view(rows)
    cards=root.locator('.rent-card');assert cards.count()==3
    assert '102 км/ч' in cards.nth(0).inner_text()
    assert root.locator('.rent-detail').is_visible()
    assert '102 км/ч' in root.locator('.rent-detail').inner_text()
    assert root.locator('.rent-grid').is_visible()
    page.wait_for_function("document.querySelector('.rent-card .rent-photo')?.naturalWidth>0")
    slider=root.get_by_role('slider',name='Срок аренды');slider.focus();page.keyboard.press('End')
    assert slider.input_value()=='8' and '1 440' in root.locator('.rent-total').inner_text()
    root.get_by_role('button',name='Цвет 3',exact=True).click()
    root.get_by_role('button',name='Арендовать сейчас').click()
    assert calls('client.rentcar.buy')==[['client.rentcar.buy',8,2,8,1440]]
    cards.nth(1).locator('button').click()
    assert '142 км/ч' in root.locator('.rent-detail').inner_text()
    assert slider.input_value()=='1' and '400' in root.locator('.rent-total').inner_text()
    cards.nth(2).locator('button').click()
    assert root.get_by_role('slider').count()==0
    assert '—' in root.locator('.rent-detail').inner_text()
    root.get_by_role('button',name='Арендовать сейчас').click()
    assert calls('client.rentcar.buy')[-1]==['client.rentcar.buy',95,0,1,0]
    for w,h in [(1920,1080),(1280,720),(1024,576),(800,600)]:
        page.set_viewport_size({'width':w,'height':h})
        for panel in root.locator('.rent-grid,.rent-detail').all():
            b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=w+1 and b['y']>=0 and b['y']+b['height']<=h+1,b
    page.keyboard.press('Escape');assert calls('client.rentcar.exit')==[['client.rentcar.exit']]
    open_view([]);assert root.get_by_role('button',name='Арендовать сейчас').count()==0
    assert not errors,errors
    print('PASS rental REGAL CEF: live speed, simultaneous layout, exact quote, color/duration reset, job, empty and responsive')
    browser.close()
