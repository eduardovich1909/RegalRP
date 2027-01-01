"""Actual packaged HUD on owner's 1280x1024 window: compact chat, actual bound keys, narrow promo filter."""
import os,base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1280,'height':1024})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.mp={events:{add:()=>{},remove:()=>{}},trigger:()=>{},invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.chat==='object' && typeof window.router==='object'")
    page.evaluate("""window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true);window.hudStore.isPlayer(true);window.hudStore.isHelp(true);window.hud.updateSafeZone(1280,1024,0.96,1280/1024);
        window.chat.updateConfig(JSON.stringify({Timestamp:true,ChatShadow:false,Fontsize:13,Pagesize:5,Widthsize:35,ChatOpacity:100,Transition:0}));
        [[62,114],[12,73],[9,69],[31,71],[30,38],[8,0],[27,116],[45,0],[49,0]].forEach(([i,k])=>window.keysStore.updateName(i,k));
        window.setServerName('REGAL RP');window.serverStore.serverOnline(1);window.serverStore.serverPlayerId(0);window.charStore.charMoney(10650);window.charStore.charBankMoney(0);window.hudStore.worldWeather('SNOW');window.hudStore.street('Бульвар Инносенс');window.hudStore.area('Строберри');
        window.chat.addMessage('Добро пожаловать в !{#D6293E}REGAL RP!{#FFF}. Помощь: F10, администрация: /report.');
        window.chat.addMessage('⭐ Хочешь сделать свой сервер еще лучше? Получай бесплатные обновления для этого мода и не только, заходи на сайт – !{#FFFF00}RAGEMP.PRO');
        window.chat.addMessage('Игрок: я видел сайт RAGEMP.PRO');""")
    chat=page.locator('.regal-passive-chat');chat.wait_for();assert chat.locator('p').count()==2
    assert 'Хочешь сделать свой сервер' not in chat.inner_text() and 'Игрок: я видел сайт' in chat.inner_text()
    assert chat.locator('.regal-chat-time').count()==2
    bb=chat.bounding_box();assert bb['width']<=420 and bb['y']<150,bb
    assert float(chat.locator('p').first.evaluate("e=>parseFloat(getComputedStyle(e).fontSize)"))<=12
    hints=page.locator('.regal-hints');hints.wait_for();assert hints.locator('.regal-hint').count()==4
    assert 'Нет' not in hints.inner_text() and 'Навигатор' in hints.inner_text()
    assert hints.bounding_box()['y']>300
    assert hints.locator('[data-bind="9"] .regal-hint-key').inner_text()=='E'
    assert hints.locator('[data-bind="30"] .regal-hint-key').inner_text()=='↑'
    left=hints.locator('.regal-hint-key').evaluate_all('els=>els.map(e=>e.getBoundingClientRect().left)');assert max(left)-min(left)<1
    assert page.locator('.regal-server-identity').inner_text().count('REGAL RP')==1
    assert page.locator('.placetime__buttons .playerinfo__box').count()==0
    if os.environ.get('REGAL_HUD_CHAT_SNAPSHOT'):
        bg=base64.b64encode(Path('src_cef/src/views/games/other/images/bg.png').read_bytes()).decode()
        page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",bg)
        page.screenshot(path=os.environ['REGAL_HUD_CHAT_SNAPSHOT'])
    for i in range(8):page.evaluate('i=>window.chat.addMessage("Сообщение "+i)',i)
    assert chat.locator('p').count()==5 and 'Сообщение 7' in chat.inner_text()
    page.evaluate("window.chat.updateConfig(JSON.stringify({Timestamp:false,ChatShadow:true,Fontsize:18,Pagesize:9,Widthsize:70,ChatOpacity:100,Transition:0}));window.hudStore.isInputToggled(true)")
    assert page.locator('.regal-passive-chat').count()==0
    page.locator('.hudevo__chat_input').wait_for();assert not errors,errors
    print('PASS actual 1280×1024 HUD: compact latest chat, promo exact-filter, assigned keys, middle-right hints, preserved interactive settings')
    browser.close()
