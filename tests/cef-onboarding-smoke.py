"""Actual packaged PlayerAuthentication/PlayerCustomization routes, only native MP mocked."""
import json, os,base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
snap=os.environ.get('REGAL_ONBOARDING_SNAPSHOTS')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__regalCalls.push(x),invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=90000)
    page.wait_for_function("typeof window.router==='object'&&typeof window.accountStore==='object'&&typeof window.initCustomizations==='function'")
    def shot(name):
        if snap:
            os.makedirs(snap,exist_ok=True)
            fixture=Path('src_cef/src/views/games/other/images/bg.png')
            if fixture.exists():page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",base64.b64encode(fixture.read_bytes()).decode())
            page.screenshot(path=os.path.join(snap,name+'.png'))
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    def clean():page.evaluate('window.__regalCalls=[]')
    def room():
        page.evaluate("window.FadeScreen(false,0);window.router.setView('PlayerAuthentication')")
    def in_bounds(locator):
        b=locator.bounding_box();v=page.viewport_size
        assert b and b['x']>=-1 and b['y']>=-1 and b['x']+b['width']<=v['width']+1 and b['y']+b['height']<=v['height']+1,b
    room();page.evaluate("window.accountStore.accountLogin('preview_account')")
    page.get_by_role('heading',name='ДОБРО ПОЖАЛОВАТЬ').wait_for()
    shot('00-welcome')
    clean();page.get_by_role('button',name='Войти в игру').click()
    page.get_by_role('heading',name='АВТОРИЗАЦИЯ').wait_for()
    assert calls('client:OnSignInv2')==[]
    page.get_by_role('textbox',name='Введите логин или почту').fill('preview_account')
    page.locator('input[type=password]').fill('Pass123!Test')
    shot('01-login')
    clean();page.get_by_role('checkbox',name='Запомнить меня').uncheck()
    page.get_by_role('button',name='Войти',exact=True).click()
    assert calls('client:OnSignInv2')==[['client:OnSignInv2','preview_account','Pass123!Test',False]],calls('client:OnSignInv2')
    page.get_by_role('button',name='Забыли пароль?').click()
    page.get_by_role('heading',name='Восстановление доступа').wait_for()
    page.get_by_role('textbox',name='Логин').fill('preview_account')
    clean();page.get_by_role('button',name='Получить код').click()
    assert calls('restorepass')==[['restorepass',0,'preview_account','']],calls('restorepass')
    page.evaluate("window.events.callEvent('cef.authentication.restoreStep',1)")
    page.get_by_role('textbox',name='Код из письма').fill('123')
    assert page.get_by_role('button',name='Изменить пароль').is_disabled()
    page.get_by_role('textbox',name='Код из письма').fill('12345678')
    page.locator('input[type=password]').nth(0).fill('NewSecret12345')
    page.locator('input[type=password]').nth(1).fill('NewSecret12345')
    shot('01-restore')
    clean();page.get_by_role('button',name='Изменить пароль').click()
    assert calls('restorepass')==[['restorepass',1,'12345678','NewSecret12345']],calls('restorepass')
    page.evaluate("window.accountStore.accountLogin(-1)")
    page.get_by_role('button',name='Регистрация',exact=True).click()
    page.get_by_role('heading',name='РЕГИСТРАЦИЯ').wait_for()
    inputs=page.locator('.regal-auth-form input')
    clean()
    for i,value in enumerate(['bad login','broken','short','short','PROMO']):inputs.nth(i).fill(value)
    assert page.get_by_role('button',name='Создать аккаунт').is_disabled()
    assert page.get_by_text('Логин: 3–32 латинские буквы, цифры или _').is_visible()
    assert not calls('client:OnSignUpv2')
    for i,value in enumerate(['regal_user','regal@example.test','Pass123!Test','Pass123!Test','PROMO']):inputs.nth(i).fill(value)
    assert page.get_by_role('button',name='Создать аккаунт').is_enabled()
    for w,h in [(1920,1080),(1366,768),(1280,1024)]:
        page.set_viewport_size({'width':w,'height':h})
        in_bounds(page.locator('.regal-figma-glass'))
        in_bounds(page.get_by_role('button',name='Создать аккаунт'))
        panel=page.locator('.regal-figma-glass')
        assert panel.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(23, 25, 32, 0.38)'
        assert panel.locator('.regal-figma-field').first.evaluate('e=>getComputedStyle(e).backgroundColor') in ['rgba(255, 255, 255, 0.075)','rgba(214, 41, 62, 0.13)']
        shot('02-register-'+str(w))
    page.set_viewport_size({'width':1920,'height':1080})
    shot('02-register')
    clean();page.get_by_role('button',name='Создать аккаунт').click()
    assert calls('client:OnSignUpv2')==[['client:OnSignUpv2','regal_user','regal@example.test','PROMO','Pass123!Test','Pass123!Test']],calls('client:OnSignUpv2')
    page.evaluate("window.listernEvent('isSendEmailMessage',true)")
    page.get_by_role('textbox',name='Код из письма').fill('12345678')
    clean();page.locator('.regal-verification-card').get_by_role('button',name='Подтвердить →',exact=True).click()
    assert calls('client.registration.verify')==[['client.registration.verify','12345678']]
    page.evaluate("window.listernEvent('isSendEmailMessage',false)")
    account={'Login':'preview_account','Redbucks':500,'LastSelectCharUUID':123,'charsSlot':[123,-1,-2,-2,-2,-2,-2,-2,-2],
             'chars':{'123':{'ban':False,'Data':{'UUID':123,'FirstName':'Artem','LastName':'Hayes','LVL':15,'EXP':5,'Money':83500,'BankMoney':745000,'FractionID':1,'OrganizationID':0,'houseId':'+','DeleteData':'-','SpawnPreview':{'0':{'x':200,'y':-800,'label':'Последняя сохранённая позиция'},'2':{'x':-600,'y':450,'label':'Дом № 12'},'1':{'x':440,'y':-980,'label':'База фракции'}}}}}}
    page.evaluate("(account)=>{window.accountStore.accountData(JSON.stringify(account));window.accountStore.accountLogin('preview_account');window.accountStore.accountRedbucks(500)}",account)
    page.evaluate("window.initCustomizations()")
    page.evaluate("window.events.callEvent('cef.authentication.setView','Chars')")
    page.get_by_role('button',name='Artem Hayes').wait_for()
    assert page.locator('.regal-character-card').count()==3
    cards=page.locator('.regal-character-list');assert cards.bounding_box()['y']>page.viewport_size['height']*.65
    assert cards.evaluate('e=>getComputedStyle(e).gridTemplateColumns.split(" ").length')==3
    heights=page.locator('.regal-character-card').evaluate_all('es=>es.map(e=>e.getBoundingClientRect().height)');assert max(heights)-min(heights)<=1,heights
    page.get_by_role('button',name='Artem Hayes').click()
    page.get_by_role('button',name='Начать игру').wait_for()
    shot('03-selection')
    clean();page.wait_for_timeout(10500);assert not calls('client:OnSelectCharacterv2'),'unexpected auto spawn'
    clean();page.get_by_role('button',name='Начать игру').focus();page.keyboard.press('Enter')
    page.get_by_role('heading',name='Где появиться?').wait_for()
    assert not calls('client:OnSelectCharacterv2'),'same Enter key release unexpectedly spawned player'
    assert page.locator('.regal-spawn-card').count()==3
    assert page.locator('.regal-spawn-map-viewport').is_visible()
    page.get_by_role('button',name='Приблизить карту').click();page.get_by_role('button',name='К выбранной точке').click()
    page.get_by_role('button',name='Скрыть карту').click();assert page.locator('.regal-spawn-map-viewport').count()==0
    page.get_by_role('button',name='Показать карту',exact=True).click();assert page.locator('.regal-spawn-map-viewport').is_visible()
    page.locator('.regal-spawn-card').filter(has_text='Дома').click()
    shot('04-spawn')
    clean();page.get_by_role('button',name='Появиться в мире').click()
    assert calls('client:OnSelectCharacterv2')==[['client:OnSelectCharacterv2',123,2]],calls('client:OnSelectCharacterv2')
    page.wait_for_timeout(1850)
    page.get_by_role('button',name='Назад к персонажу',exact=False).click()
    clean();page.get_by_role('button',name='Создать персонажа, слот 2').focus();page.keyboard.press('Enter')
    page.get_by_role('heading',name='Редактор внешности').wait_for()
    assert not calls('client.characters.customization.create'),'same Enter key release unexpectedly created character'
    page.get_by_role('textbox',name='Имя',exact=True).fill('Alex')
    page.get_by_role('textbox',name='Фамилия',exact=True).fill('Morgan')
    page.get_by_role('button',name='Женщина').click()
    page.wait_for_timeout(300)
    assert not page.locator('.regal-auth-nav').is_visible(),'editor tabs must replace authentication nav'
    shot('05-editor')
    for tab in ['Лицо','Особенности','Одежда','Наследственность']:
        page.locator('.regal-editor-tabs').get_by_role('button',name=tab,exact=True).click()
        assert page.locator('.regal-editor-controls').is_visible()
    clean();page.locator('.regal-editor').get_by_role('button',name='Создать персонажа →',exact=True).click()
    assert calls('client.characters.customization.create')==[['client.characters.customization.create',1,'Alex','Morgan',False]],calls('client.characters.customization.create')
    page.set_viewport_size({'width':1280,'height':1024})
    in_bounds(page.locator('.regal-character-list'));in_bounds(page.locator('.regal-editor'))
    shot('06-editor-1280')
    page.evaluate("window.router.setView('PlayerCustomization')")
    page.get_by_role('button',name='Сохранить внешность').wait_for()
    in_bounds(page.locator('.regal-editor'))
    clean();page.get_by_role('button',name='Мужчина').click();page.wait_for_timeout(300)
    page.get_by_role('button',name='Сохранить внешность').click()
    assert len(calls('client.characters.customization.create'))==1
    assert calls('client.characters.customization.create')[0][1]==0
    assert not errors,errors
    print('PASS actual packaged onboarding: login, password restore, registration/code, three character slots without auto-spawn, explicit valid spawn, customization tabs/gender/name and paid editor, 1920×1080/1280×1024')
    browser.close()
