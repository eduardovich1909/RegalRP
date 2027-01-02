"""Real packaged phone: lock screen, dock, actual server account/contacts/messages RPCs, responsive view."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_PHONE_REDESIGN_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height})
        errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
        page.set_default_timeout(10000)
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);
        if(args[0]==='client.phone.settings.display'){setTimeout(()=>window.listernEvent('phoneDisplaySettings',{brightness:args[1],doNotDisturb:args[2]}),0);return;}
        if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        const values={
            'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'',
            'rpc.phone.getMessages':JSON.stringify([{Name:'Test',Number:1234,Date:'2026-12-29T13:00:00',Type:0,Text:'Привет',IsMe:false,Status:false},{Name:'Read Contact',Number:5678,Date:'2026-12-29T12:00:00',Type:0,Text:'Хорошо',IsMe:false,Status:true}]),
            'rpc.phone.getContact':JSON.stringify({Name:'Тест Контакт',Number:1234,IsSystem:false,IsAdded:true,IsBlackList:false}),'rpc.phone.getDraftMessages':'','rpc.phone.getMessage':JSON.stringify([{Text:'Привет',Me:false,Status:2,Type:0,Date:'2026-12-29T13:00:00'},{Text:'Здравствуйте',Me:true,Status:2,Type:0,Date:'2026-12-29T13:01:00'}]),
            'rpc.phone.getRecents':JSON.stringify([{Name:'Test',Number:1234,isCall:false,duration:0,time:'2026-12-29T13:12:00'}]),
            'rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18}),
            'rpc.phone.getWeather':JSON.stringify([{weatherId:1,hour:13,minute:0,temp:18}]),
            'rpc.phone.getContacts':JSON.stringify([{Name:'Т',List:[{Name:'Тест Контакт',Number:1234,IsSystem:false}]}]),
            'rpc.phone.settings.isAir':false,'rpc.phone.settings.forbesVisible':false,'rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false})
        };
        if(Object.hasOwn(values,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:values[req.name]})),0);
        },invoke:()=>{}};""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000)
        page.wait_for_function("typeof window.router==='object'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charName('Artem Hayes');window.charStore.charBankMoney(12500);window.serverStore.serverDateTime('2026-12-29T13:14:00+03:00');window.hudStore.isHudNewPhone(true)")
        root=page.locator('#newphone .newphone__image')
        lock=root.locator('.regal-phone-lock')
        lock.get_by_text('13:14',exact=True).last.wait_for()
        lock.get_by_text('Непрочитанных: 1',exact=True).wait_for()
        lock.get_by_text('Пропущенные звонки: 1',exact=True).wait_for()
        assert lock.get_by_text('18°',exact=True).count()==1
        assert root.locator('.regal-phone-home').count()==0
        if snapshot:root.screenshot(path=f'{snapshot}/lock-{width}.png')
        lock.get_by_role('button',name='Разблокировать телефон',exact=True).click()
        home=root.locator('.regal-phone-home');home.wait_for()
        assert home.locator('.regal-app-grid button').count()>=13
        assert home.get_by_role('button',name='Имущество',exact=True).count()==0
        assert home.locator('.regal-phone-dock button').count()==4
        assert home.locator('.regal-phone-dock').get_by_role('button',name='Камера',exact=True).count()==1
        assert home.locator('.regal-app-grid').get_by_role('button',name='Контакты',exact=True).count()==1
        assert home.get_by_role('button',name='GPS',exact=True).count()==0
        assert home.locator('.regal-phone-dock .regal-approved-icon').count()==4
        home.locator('.regal-weather-widget').wait_for()
        assert home.locator('.regal-weather-widget').get_by_text('18°',exact=True).count()==1
        if snapshot:root.screenshot(path=f'{snapshot}/home-{width}.png')
        home.get_by_role('button',name='Контакты',exact=True).click()
        root.locator('.newphone__contacts_element').filter(has_text='Тест Контакт').wait_for()
        assert root.get_by_text('Artem Hayes',exact=True).count()==1
        if snapshot:root.screenshot(path=f'{snapshot}/contacts-{width}.png')
        root.get_by_role('button',name='Главный экран телефона',exact=True).click()
        home.get_by_role('button',name='Настройки',exact=True).click()
        root.get_by_text('Настройки',exact=True).wait_for()
        assert root.get_by_text('Artem Hayes',exact=True).count()==1
        if snapshot:root.screenshot(path=f'{snapshot}/settings-{width}.png')
        root.get_by_role('switch',name='Не беспокоить').wait_for()
        root.get_by_role('switch',name='Не беспокоить').check()
        page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.phone.settings.display'&&x[1]===100&&x[2]===true)")
        slider=root.get_by_role('slider',name='Яркость')
        slider.evaluate("e=>{e.value=60;e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}))}")
        page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.phone.settings.display'&&x[1]===60&&x[2]===true)")
        assert 'brightness(0.6)' in root.evaluate('e=>getComputedStyle(e).filter')
        slider.evaluate("e=>{e.value=100;e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}))}")
        root.get_by_role('switch',name='Не беспокоить').uncheck()
        root.locator('.newphone__settings_element').filter(has_text='Обои').click()
        assert root.locator('.newphone__settings_imageselector').count()==7
        root.get_by_role('button',name='Главный экран телефона',exact=True).click()
        home.get_by_role('button',name='Телефон',exact=True).click()
        missed=root.locator('.newphone__recent_name.regal-recent-missed')
        missed.wait_for()
        assert missed.evaluate('e=>getComputedStyle(e).color')=='rgb(255, 59, 48)'
        root.get_by_role('button',name='Информация: Test',exact=True).click()
        root.locator('.regal-recent-detail').get_by_text('Пропущенный',exact=True).wait_for()
        assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.call')")
        if snapshot:root.screenshot(path=f'{snapshot}/recents-{width}.png')
        root.get_by_role('button',name='Главный экран телефона',exact=True).click()
        home.get_by_role('button',name='Сообщения',exact=True).click()
        pending=root.locator('.newphone__messages_element')
        pending.first.wait_for()
        assert pending.count()==2
        assert pending.first.locator('.newphone__circle_count').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(41, 151, 255)'
        assert pending.first.locator('.newphone__messages_time').evaluate('e=>getComputedStyle(e).color')=='rgb(146, 152, 164)'
        assert pending.nth(1).locator('.newphone__messages_time').evaluate('e=>getComputedStyle(e).color')=='rgb(146, 152, 164)'
        if snapshot:root.screenshot(path=f'{snapshot}/messages-{width}.png')
        pending.first.click()
        root.locator('.newphone__messages_sms').first.wait_for()
        assert root.locator('.newphone__messages_sms').first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(28, 28, 30)'
        if snapshot:root.screenshot(path=f'{snapshot}/chat-{width}.png')
        root.get_by_role('button',name='Главный экран телефона',exact=True).click()
        home.get_by_role('button',name='Банк',exact=True).click()
        bank=root.locator('.regal-bank-screen');bank.wait_for()
        assert '12' in bank.locator('.regal-bank-card strong').inner_text() and '500' in bank.locator('.regal-bank-card strong').inner_text()
        if snapshot:root.screenshot(path=f'{snapshot}/bank-{width}.png')
        bank.get_by_role('button',name='Найти банкомат',exact=False).click()
        assert page.evaluate("window.__regalCalls.some(x=>x[0]==='gps.name'&&x[1]==='Ближайший банкомат')")
        assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.close')")
        bounds=root.bounding_box();assert bounds['x']>=0 and bounds['y']>=0 and bounds['x']+bounds['width']<=width+1 and bounds['y']+bounds['height']<=height+1
        assert not errors,errors
        print(f'PASS {width}x{height}: actual lock/weather/unread/missed, 4-app dock, contacts/settings, Fleeca balance and ATM route')
        page.close()
    browser.close()
