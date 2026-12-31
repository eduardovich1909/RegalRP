"""Actual CEF camera launch/cancel route; native actions are recorded at the bridge."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
    window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);
        if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        const values={'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]','rpc.phone.getGallery':'[]','rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,temp:18})};
        if(Object.hasOwn(values,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:values[req.name]})),0);
    },invoke:()=>{}};""")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudNewPhone(true)")
    root=page.locator('#newphone .newphone__image')
    root.get_by_role('button',name='Разблокировать телефон',exact=True).click()
    home=root.locator('.regal-phone-home');home.wait_for()
    for attempt in range(2):
        page.evaluate('window.__regalCalls=[]')
        home.get_by_role('button',name='Камера',exact=True).click()
        popup=page.locator('#photo.regal-camera');popup.wait_for()
        page.wait_for_function("window.__regalCalls.some(x=>x[0]==='camera.open'&&x[1]===true&&x[2]===true)")
        assert 'TAB' not in popup.inner_text()
        assert popup.locator('.camera-corner').count()==4
        assert popup.locator('.camera-shutter').count()==1
        assert popup.locator('.camera-hint').first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(0, 0, 0, 0)'
        page.keyboard.press('Tab')
        assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='camera.freemode')")
        page.keyboard.press('Escape')
        page.wait_for_function("window.__regalCalls.some(x=>x[0]==='camera.close')")
        assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.close')"),'Escape must cancel camera, not whole phone'
        page.evaluate("window.events.callEvent('camera.close',false)")
        popup.wait_for(state='detached');home.wait_for()
        assert not errors,errors
    # The same action must also work in selfie mode without exposing free camera.
    home.get_by_role('button',name='Камера',exact=True).click();popup.wait_for()
    page.evaluate("""window.events.callEvent('camera.update',JSON.stringify({isPhoneThisFrame:true,isDofEnabled:true,timeCycle:'Фильтр 1',animName:'Действие',emotion:'Эмоция 1'}))""")
    assert 'Боке' in popup.inner_text() and 'SHIFT' in popup.inner_text() and 'TAB' not in popup.inner_text()
    page.evaluate("window.events.callEvent('camera.close',false)");home.wait_for()
    assert not errors,errors
    print('PASS actual camera CEF: launch, native bridge flag, two Escape returns, no TAB, selfie controls, transparent hint overlays')
    browser.close()
