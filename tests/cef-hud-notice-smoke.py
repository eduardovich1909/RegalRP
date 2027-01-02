"""Production packaged CEF: five notification categories, timer, safe-zone prompt flow."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.mp={events:{add:()=>{},remove:()=>{}},trigger:()=>{},invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.hudEnter==='function' && typeof window.notification==='function'")
    page.evaluate("""window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true);window.hudStore.isPlayer(true);window.chat.addMessage('Проверка положения чата');window.keysStore.updateName(9,69);window.keysStore.updateName(39,76)""")
    chat=page.locator('.regal-passive-chat');chat.wait_for()
    for w,h in [(1920,1080),(1280,1024)]:
        page.set_viewport_size({'width':w,'height':h})
        page.evaluate("([w,h])=>window.hud.updateSafeZone(w,h,.96,w/h)",[w,h])
        page.evaluate("window.hudEnter(-1)")
        y=chat.bounding_box()['y']
        page.evaluate("window.hudEnter('PublicParkingService')")
        prompt=page.locator('.regal-interaction-card');prompt.wait_for()
        b=prompt.bounding_box(); assert b['y']>=0 and b['x']>=0
        assert prompt.locator('kbd').inner_text()=='E'
        assert chat.bounding_box()['y']>=b['y']+b['height']+4
        if os.environ.get('REGAL_NOTICE_SNAPSHOT_DIR'): page.screenshot(path=os.path.join(os.environ['REGAL_NOTICE_SNAPSHOT_DIR'],f'prompt-{w}.png'))
        page.evaluate("window.hudEnter('EnterHouse')")
        assert prompt.count()==2
        assert prompt.nth(1).locator('kbd').inner_text()=='L'
        assert chat.bounding_box()['y']>=prompt.nth(1).bounding_box()['y']+prompt.nth(1).bounding_box()['height']
        page.evaluate("window.hudEnter(-1)")
        prompt.wait_for(state='detached')
        assert abs(chat.bounding_box()['y']-y)<1
    # Render all five independently without assuming HUD settings allow all five simultaneously.
    for typ in ['alert','information','warning','error','success']:
        page.evaluate("type=>window.notification(JSON.stringify([{type,elements:'<b>Точный текст</b> — содержание',timeout:5000,endtime:Date.now()+5000,percent:100}]))",typ)
        card=page.locator('.regal-notification-card');card.wait_for()
        assert card.evaluate("(e,t)=>e.classList.contains(t)",typ)
        assert card.locator('b').inner_text()=='Точный текст'
        assert 'Уведомление' not in card.inner_text()
        b=card.bounding_box();assert b['y']>700 and abs(b['x']+b['width']/2-640)<2
        assert card.locator('svg path').get_attribute('d')
        if os.environ.get('REGAL_NOTICE_SNAPSHOT_DIR'): card.screenshot(path=os.path.join(os.environ['REGAL_NOTICE_SNAPSHOT_DIR'],f'notice-{typ}.png'))
        page.evaluate("type=>window.notification(JSON.stringify([{type,elements:'<b>Точный текст</b> — содержание',timeout:5000,endtime:Date.now()+5000,percent:0}]))",typ)
        assert card.locator('.regal-notification-timer span').evaluate("e=>parseFloat(e.style.transitionDuration)>0")
    page.evaluate("window.notification(false)")
    card.wait_for(state='detached')
    assert not errors,errors
    print('PASS five notice categories, text & timer; E and EnterHouse shift chat at two resolutions')
    browser.close()
