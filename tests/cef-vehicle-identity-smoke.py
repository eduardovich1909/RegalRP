"""Actual built CEF, mocked showroom bridge only. Does not connect to game."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(URL).hostname in ('localhost','127.0.0.1')
rows=[dict(index=i,modelName=m,price=100000+i,gosPrice=100000,personalPrice=100000,familyPrice=None,speed=100,boost=.4,seat=4,invslots=20)
      for i,m in enumerate(['Camry','AUDIR8','BMWM5','Bugatti','ZagatoSB','corsita','greenwood','quad1','Coquette4'])]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>window.__regalCalls.push(args),invoke:()=>{}};")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.router.setView('BusinessAutoShop')")
    page.wait_for_function("window.authShop && typeof window.authShop.ready==='function'")
    page.evaluate("(r)=>{window.authShop.data(JSON.stringify(r),false,'RL display fixture');window.authShop.ready(0,true)}",rows)
    root=page.locator('#autoshop');cards=root.locator('.vehicle');cards.first.wait_for()
    expected=['Toyota Camry','Audi R8','BMW M5 F90','Bugatti Chiron','Aston Martin Vanquish Zagato Shooting Brake','Lampadati Corsita','Bravado Greenwood','Неизвестная модель','Coquette D10']
    for i,name in enumerate(expected):
        card=cards.nth(i);assert card.locator('.regal-vehicle-name').inner_text()==name
        assert card.locator('.regal-rl').count()==int(i<5)
    assert root.locator('.model-heading .regal-rl').count()==1
    assert root.locator('.model-heading .regal-vehicle-name').inner_text()=='Toyota Camry'
    assert root.locator('.catalog-list').evaluate('e=>getComputedStyle(e).scrollbarWidth')=='none'
    request=0
    for width,height in [(1920,1080),(1280,720)]:
        page.set_viewport_size({'width':width,'height':height})
        for i in [0,4]:
            card=cards.nth(i);card.scroll_into_view_if_needed()
            label=card.locator('.regal-vehicle-title');badge=card.locator('.regal-rl')
            lb=label.bounding_box();bb=badge.bounding_box();assert bb['x']>=lb['x'] and bb['x']+bb['width']<=lb['x']+lb['width']+1
        cards.nth(4).click()
        request+=1;page.evaluate("r=>window.authShop.ready(4,true,r)",request)
        assert root.locator('.model-heading .regal-vehicle-name').inner_text()==expected[4]
        assert root.locator('.model-heading .regal-rl').count()==1
        cards.nth(0).click();request+=1;page.evaluate("r=>window.authShop.ready(0,true,r)",request)
    assert ['auto','model',4,1] in page.evaluate("window.__regalCalls")
    if os.environ.get('REGAL_RL_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_RL_SNAPSHOT'])
    assert not errors,errors
    print('PASS actual built showroom CEF: 5 mapped, 4 non-RL, exact original model index, 1920/1280 width badge, no visible scrollbar')
    browser.close()
