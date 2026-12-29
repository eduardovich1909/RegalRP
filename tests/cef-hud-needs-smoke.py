"""Production HUD survival alerts only on actual zero needs; never guess unknown health."""
import os
import base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.mp={events:{add:()=>{},remove:()=>{}},trigger:()=>{},invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object' && typeof window.charStore.survivalNeeds==='function'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true);window.hudStore.isPlayer?.(true)")
    page.evaluate("window.charStore.charMoney(24580);window.charStore.charBankMoney(186400);window.hudStore.worldWeather('CLEAR');window.serverStore.serverOnline(628);window.serverStore.serverPlayerId(2147);window.setServerName('Сервер 01');window.hudStore.street('Пиллбокс-Хилл');window.hudStore.area('Лос-Сантос');window.charStore.survivalNeeds(68,54)")
    page.wait_for_timeout(300)
    assert page.locator('.survival-needs').count()==0,'normal survival needs must not clutter HUD'
    assert '24 580' in page.locator('[data-hud-wallet="cash"]').inner_text().replace('\xa0',' ').replace('\u202f',' ')
    assert '186 400' in page.locator('[data-hud-wallet="bank"]').inner_text().replace('\xa0',' ').replace('\u202f',' ')
    assert page.locator('.world-weather').inner_text()=='Ясно'
    assert '628 онлайн' in page.locator('.regal-server-identity').inner_text()
    page.evaluate("window.hudStore.worldWeather('INVALID')")
    page.locator('.world-weather').wait_for(state='detached')
    page.evaluate("window.hudStore.worldWeather('CLEAR')")
    page.evaluate('window.charStore.survivalNeeds(68,0)')
    page.locator('[data-need="thirst"]').wait_for()
    assert page.locator('[data-need="hunger"]').count()==0
    assert page.locator('[data-need="thirst"]').get_attribute('title')=='Нужно выпить воды.'
    page.evaluate('window.charStore.survivalNeeds(0,0)')
    page.locator('[data-need="hunger"]').wait_for();assert page.locator('[data-need="thirst"]').count()==1
    if os.environ.get('REGAL_FULL_HUD_SNAPSHOT'):
        bg=base64.b64encode(Path('src_cef/src/views/games/other/images/bg.png').read_bytes()).decode()
        m=base64.b64encode(Path('src_cef/src/views/player/hudevo/phonenew/assets/images/map_dark.png').read_bytes()).decode()
        page.evaluate("""([bg,m])=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';window.hud.updateSafeZone(1920,1080,0.96,16/9);const map=document.querySelector('.hudevo__map');map.style.backgroundImage='url(data:image/png;base64,'+m+')';map.style.backgroundSize='cover';window.vehicleState.telemetry({active:true,epoch:10,speed:94,maxSpeed:240,fuel:{liters:80,capacity:200,applicable:true},gear:3,engine:true,locked:true,lowBeam:false,highBeam:true,belt:true,beltSupported:true,cruise:false,tripKm:1.2345,doorState:'closed'});window.hudStore.inVehicle(true);window.hudStore.isHelp(false);}""",[bg,m])
        page.locator('#regal-vehicle-hud').wait_for();page.wait_for_timeout(600);page.screenshot(path=os.environ['REGAL_FULL_HUD_SNAPSHOT'])
    page.evaluate('window.charStore.survivalNeeds(1,1)');page.locator('.survival-needs').wait_for(state='detached')
    assert not errors,errors
    page.set_viewport_size({'width':1280,'height':720})
    page.evaluate('window.hud.updateSafeZone(1280,720,0.96,16/9);window.charStore.survivalNeeds(0,0)')
    page.locator('[data-need="hunger"]').wait_for()
    assert page.locator('[data-hud-wallet="bank"]').is_visible()
    box=page.locator('[data-hud-wallet="bank"]').bounding_box();assert box['x']>=0 and box['x']+box['width']<=1280 and box['y']+box['height']<=720,box
    print('PASS actual HUD: nonzero hidden, exact zero icons, tooltips, recovery hides')
    browser.close()
