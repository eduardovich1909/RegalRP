"""Approved passport through actual PlayerDocumets route, identity data and close events."""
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
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='dochide')setTimeout(()=>window.router.setHud(),0);},invoke:()=>{}};""")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setView('PlayerDocumets',{page:'passport',data:{gender:'Мужской',name:'Artem',surname:'Hayes',dateReg:'28.12.2026',cardNO:1,lic:[true,true,false,false,false,false,false,true,true]}})")
    root=page.locator('.regal-passport');root.wait_for()
    assert root.get_by_text('Artem',exact=True).count()==1
    assert root.get_by_text('Hayes',exact=True).count()==1
    assert root.get_by_text('№ 000001',exact=True).count()==1
    assert root.get_by_text('28.12.2026',exact=True).count()==1
    slots=root.locator('[data-passport-license]');assert slots.count()==9
    assert root.locator('[data-active=true]').count()==4
    assert slots.nth(1).evaluate('e=>getComputedStyle(e).color')=='rgb(244, 244, 245)'
    assert slots.nth(2).evaluate('e=>getComputedStyle(e).color')=='rgb(102, 102, 108)'
    assert root.locator('.rp-portrait').evaluate('e=>e.complete&&e.naturalWidth>0')
    if os.environ.get('REGAL_PASSPORT_SNAPSHOT'):
        page.screenshot(path=os.environ['REGAL_PASSPORT_SNAPSHOT'])
    page.keyboard.press('Escape')
    page.wait_for_function("window.__regalCalls.filter(a=>a[0]==='dochide').length===1")
    root.wait_for(state='detached')
    page.set_viewport_size({'width':1280,'height':720})
    page.evaluate("window.router.setView('PlayerDocumets',{page:'passport',data:{gender:'Женский',name:'Anna',surname:'May',dateReg:'01.01.2027',cardNO:2,lic:[]}})")
    root.wait_for();assert root.locator('[data-active=true]').count()==0
    assert root.get_by_text('Anna',exact=True).count()==1
    box=root.bounding_box();assert box['x']>=0 and box['x']+box['width']<=1280 and box['y']>=0 and box['y']+box['height']<=720
    page.wait_for_function("window.__regalCalls.filter(a=>a[0]==='dochide').length===2",timeout=12000)
    assert not errors,errors
    browser.close()
    print('PASS actual passport route, nine license states, identity, ESC and 10s auto-dismiss')
