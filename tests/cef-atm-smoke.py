"""Exercise the actual packaged ATM, with only the RAGE bridge mocked."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__regalCalls.push(x),invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'&&typeof window.charStore==='object'")
    def calls():return page.evaluate("window.__regalCalls.filter(x=>['atmCB','atmVal'].includes(x[0]))")
    def clear():page.evaluate('window.__regalCalls=[]')
    page.evaluate("window.FadeScreen(false,0);window.charStore.charBankMoney(3422674);window.router.setView('PlayerAtm',{number:'00000123',holder:'Preview User'})")
    panel=page.locator('.regal-atm-panel');panel.wait_for();tiles=page.locator('.regal-atm-tile')
    assert tiles.count()==6 and 'Preview User' in panel.inner_text() and '00000123' in panel.inner_text()
    assert '3422674' in ''.join(filter(str.isdigit,page.locator('.regal-atm-balance').inner_text()))
    assert calls()==[],calls()
    if os.environ.get('REGAL_ATM_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_ATM_SNAPSHOT'])
    for i,op in enumerate([0,1,4,2,3,-1]):
        clear();tiles.nth(i).click();assert calls()==[['atmCB',1,op]],calls();page.evaluate('window.atm.reset()')
    clear();tiles.nth(0).click();page.evaluate("window.atm.open([2,' ','Сумма внесения наличных','aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa'])")
    amount=page.locator('#regal-atm-value');amount.wait_for();amount.fill('0');assert page.get_by_role('button',name='Далее').is_disabled()
    amount.fill('12abc345');assert amount.input_value()=='12345';clear();page.get_by_role('button',name='Далее').click();assert calls()==[['atmVal','12345','aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa']],calls()
    assert page.get_by_role('button',name='Проверка…').is_disabled()
    page.evaluate("window.atm.cashResult({token:'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb',status:'committed',amount:12345,cash:0,bank:3435019})")
    assert page.get_by_role('button',name='Проверка…').is_disabled()
    page.evaluate("window.charStore.charMoney(0);window.charStore.charBankMoney(3435019);window.atm.cashResult({token:'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',status:'committed',amount:12345,cash:0,bank:3435019})")
    assert panel.get_by_text('Счёт пополнен',exact=True).count()==1
    assert '12345' in ''.join(filter(str.isdigit,panel.locator('.regal-atm-cash-result').inner_text()))
    assert '3435019' in ''.join(filter(str.isdigit,page.locator('.regal-atm-balance').inner_text()))
    clear();page.get_by_role('button',name='Готово').click();assert calls()==[['atmCB',2,0]],calls()
    page.evaluate('window.atm.reset()');tiles.nth(0).click();page.evaluate("window.atm.open([2,' ','Сумма внесения наличных','cccccccccccccccccccccccccccccccc'])")
    amount.wait_for();amount.fill('123');clear();page.get_by_role('button',name='Далее').click()
    assert calls()==[['atmVal','123','cccccccccccccccccccccccccccccccc']],calls()
    page.evaluate("window.atm.cashResult({token:'cccccccccccccccccccccccccccccccc',status:'rejected',amount:0,cash:null,bank:null})")
    assert panel.get_by_text('Операция не выполнена',exact=True).count()==1
    assert '3435019' in ''.join(filter(str.isdigit,page.locator('.regal-atm-balance').inner_text()))
    clear();page.get_by_role('button',name='Готово').click();assert calls()==[['atmCB',2,0]],calls()
    page.evaluate('window.atm.reset()');tiles.nth(2).click();page.evaluate("window.atm.open([2,0,'Счет зачисления'])");amount.wait_for();amount.fill('2147483648');assert page.get_by_role('button',name='Далее').is_disabled();amount.fill('123456');clear();page.get_by_role('button',name='Далее').click();assert calls()==[['atmVal','123456']],calls()
    page.evaluate("window.atm.open([2,0,'Сумма зачисления'])");assert amount.input_value()=='';amount.fill('123');clear();page.get_by_role('button',name='Далее').click();assert calls()==[['atmVal','123']],calls()
    page.evaluate('window.atm.reset()');tiles.nth(4).click();clear();page.evaluate("window.atm.open([3,['АЗС','Магазин'],0])");rows=page.locator('.regal-atm-business-row');rows.first.wait_for();assert rows.count()==2 and calls()==[],calls();rows.nth(1).click();assert calls()==[['atmCB',3,1]],calls()
    page.evaluate("window.atm.open([2,'50/900$','Сумма зачисления']);window.router.setView('PlayerAtm',{number:'Бизнес',holder:'Магазин'})");assert '900' in page.locator('.regal-atm-limits').inner_text() and 'Магазин' in panel.inner_text()
    assert '50' in page.locator('.regal-atm-balance').inner_text() and '3435019' not in ''.join(filter(str.isdigit,page.locator('.regal-atm-balance').inner_text()))
    clear();page.keyboard.press('Escape');assert calls()==[['atmCB',2,-1]],calls()
    page.evaluate("window.atm.reset();window.router.setView('PlayerAtm',{number:'00000123',holder:'Preview User'})");page.mouse.move(0,0);page.set_viewport_size({'width':1280,'height':1024});assert tiles.count()==6
    b=panel.bounding_box();assert b['x']>=0 and b['y']>=0 and b['x']+b['width']<=1281 and b['y']+b['height']<=1025,b
    if os.environ.get('REGAL_ATM_SNAPSHOT_1280'):page.screenshot(path=os.environ['REGAL_ATM_SNAPSHOT_1280'])
    assert not errors,errors
    print('PASS actual packaged ATM: five exact menu indices and exit, guarded numeric fields, two-step transfer, manual business selection, dynamic tax/account data, responsive 1920×1080/1280×1024')
    browser.close()
