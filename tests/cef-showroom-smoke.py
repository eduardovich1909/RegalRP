"""Check actual showroom route with synthetic display quotes, not real purchases."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
rows=[
    dict(index=0,modelName="Coquette4",price=2200000,gosPrice=2750000,speed=220.1,boost=.36,seat=2,invslots=15,personalPrice=2200000,familyPrice=2750000),
    dict(index=1,modelName="T20",price=4000000,gosPrice=2750000,speed=180,boost=.4,seat=2,invslots=15,personalPrice=4000000,familyPrice=None),
    dict(index=2,modelName="unlisted_model",price=1000000,gosPrice=1800000,speed=None,boost=None,seat=None,invslots=None,personalPrice=None,familyPrice=None),
]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    root=page.locator("#autoshop")
    def open_view(donate=False):
        page.evaluate("()=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('BusinessAutoShop')}")
        root.wait_for(timeout=10000)
        page.wait_for_function("window.authShop && typeof window.authShop.ready==='function'")
        page.evaluate("([r,d])=>{window.authShop.data(JSON.stringify(r),d,'Luxor Autoroom');window.authShop.ready(0,true)}",[rows,donate])
    def close_view():
        page.evaluate("window.router.setHud()");root.wait_for(state="detached",timeout=10000)
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    open_view()
    assert root.get_by_text("Luxor Autoroom",exact=True).count()==1
    assert root.get_by_text("Coquette D10",exact=True).count()==2
    page.wait_for_function("document.querySelector('#autoshop .vehicle img')?.naturalWidth>0 && document.querySelector('#autoshop .model-heading img')?.naturalWidth>0")
    assert root.get_by_role('button',name='Купить',exact=True).is_enabled()
    assert root.get_by_role('button',name='Купить для семьи',exact=False).count()==1
    root.get_by_role('button',name='Цена',exact=True).click()
    assert 'T20' in root.locator('.vehicle').first.inner_text()
    assert 'Coquette D10' in root.locator('.vehicle.active').inner_text()
    root.locator('.vehicle').first.click()
    assert root.locator('.vehicle').last.is_enabled(),'next catalogue click must be accepted while a preview is loading'
    root.locator('.vehicle').last.click()
    root.locator('.vehicle').first.click()
    assert calls('auto')==[['auto','model',1,1],['auto','model',2,2],['auto','model',1,3]]
    assert root.get_by_role('button',name='Купить',exact=True).is_disabled()
    page.evaluate("window.authShop.ready(1,true,1); window.authShop.ready(2,true,2)")
    assert 'T20' in root.locator('.vehicle.active').inner_text()
    assert root.get_by_role('button',name='Купить',exact=True).is_disabled()
    page.evaluate("window.authShop.ready(1,true,3)")
    assert root.get_by_role('button',name='Купить',exact=True).is_enabled()
    assert root.get_by_role('button',name='Купить для семьи',exact=False).count()==0
    root.get_by_role('button',name='Красный',exact=True).click()
    assert calls('auto')[-1]==['auto','color',2]
    root.get_by_role('button',name='Купить',exact=True).click()
    assert calls('buyAuto')==[['buyAuto',1]]
    close_view();open_view()
    if os.environ.get('REGAL_SHOWROOM_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_SHOWROOM_SNAPSHOT'])
    page.set_viewport_size({"width":1280,"height":720})
    for panel in root.locator('.panel').all():
        b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=1280 and b['y']>=0 and b['y']+b['height']<=720
    assert root.get_by_role('button',name='Купить для семьи',exact=False).is_visible()
    root.get_by_role('button',name='Купить для семьи',exact=False).click()
    assert calls('buyAuto')==[['buyAuto',2]]
    close_view();open_view(True)
    assert 'RC' in root.locator('.purchase > strong').inner_text() and 'RB' not in root.locator('.purchase > strong').inner_text()
    root.get_by_role('button',name='FT · $300',exact=True).click()
    assert calls('testDrive')==[['testDrive',2]]
    close_view();open_view()
    root.locator('.vehicle').last.click();page.evaluate("window.authShop.ready(2,true,1)")
    assert root.get_by_role('button',name='Купить',exact=True).count()==0
    assert root.locator('.vehicle.active img').count()==0
    assert root.locator('.specs strong').first.inner_text()=='—'
    page.keyboard.press('Escape');assert calls('closeAuto')==[['closeAuto']]
    close_view();assert not errors,errors
    print('PASS actual showroom CEF: real asset, sorting, model wait, color, eligible exact personal/family, RC, test drive, empty data, close, 1920 and 1280 layout')
    browser.close()
