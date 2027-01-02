"""Packaged F6 UI, synthetic authorized server snapshot only; no actual mutation."""
import os,json
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
snap={'code':'ready','scope':'scope','request':'request','actor':{'id':0,'uuid':77,'rank':10,'name':'Preview Owner'},
'players':[{'id':4,'uuid':228,'key':'player4','name':'Preview Player','level':8,'adminLevel':4,'dimension':0,'actions':['player.stats','player.property','player.freeze','player.kick','player.health','economy.giveCash','faction.setLeader','admin.rank','admin.revoke']},{'id':7,'uuid':231,'key':'player7','name':'Other Player','level':2,'adminLevel':0,'actions':['admin.grant']}],
'vehicles':[{'id':12,'key':'v12','model':'Dilettante','plate':'DEMO 123','access':'Личный','actions':['vehicle.flip','vehicle.repair']}],
'staff':[{'id':4,'uuid':228,'key':'player4','name':'Preview Player','adminLevel':4,'actions':['admin.rank','admin.revoke']}],
'actions':['vehicle.createAdmin','vehicle.deleteMine','world.time','world.weather','world.lights','admin.stopSpectate'],'factions':[{'id':1,'name':'Правительство'}],'weather':[{'id':2,'name':'Ясно'}]}
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__calls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__calls.push(x),invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("()=>{window.FadeScreen(false,0);window.router.setView('PlayerRegalAdmin',{code:'rejected'})}")
    assert page.locator('.regal-admin-panel').count()==0
    page.evaluate("data=>window.router.setView('PlayerRegalAdmin',data)",snap)
    panel=page.locator('.regal-admin-panel');panel.wait_for()
    assert panel.get_by_text('Репорты',exact=True).count()==0
    page.locator('.admin-row').filter(has_text='Preview Player').click()
    assert panel.get_by_role('button',name='Бан',exact=True).count()==0
    assert panel.get_by_role('button',name='Заморозить',exact=True).count()==1
    select=page.get_by_role('button',name='Кик',exact=True);select.click()
    page.locator('.admin-form input').fill('Test reason')
    page.get_by_role('button',name='Продолжить',exact=True).click()
    call=page.evaluate("window.__calls.filter(c=>c[0]==='client.regal.admin.submit').at(-1)")
    assert call[2:]==['scope','player.kick','player4','{"reason":"Test reason"}',''],call
    page.evaluate("q=>window.regalAdminResult(JSON.stringify(q))",{'request':call[1],'scope':'scope','actionId':'player.kick','code':'confirmation','message':'Серверная проверка','confirmationToken':'server-quote'})
    page.get_by_role('button',name='Подтвердить',exact=True).click()
    confirmed=page.evaluate("window.__calls.filter(c=>c[0]==='client.regal.admin.submit').at(-1)")
    assert confirmed[2:]==['scope','player.kick','player4','{"reason":"Test reason"}','server-quote'],confirmed
    page.evaluate("q=>window.regalAdminResult(JSON.stringify(q))",{'request':confirmed[1],'scope':'scope','actionId':'player.kick','code':'dispatched','message':'Выполнено'})
    for tab,pick in [('Игроки','Preview Player'),('Транспорт','Dilettante'),('Экономика',None),('Мир и фракции',None),('Администрация','Preview Player')]:
        page.locator('.admin-sidebar').get_by_role('button',name=tab).click()
        if pick:page.locator('button.admin-row').filter(has_text=pick).click()
        elif tab=='Экономика':page.get_by_role('button',name='Наличные').click();page.locator('.admin-detail select').select_option('player4')
        else:page.get_by_role('button',name='Время').click()
        if os.environ.get('REGAL_ADMIN_SNAPSHOT_DIR'):page.screenshot(path=os.path.join(os.environ['REGAL_ADMIN_SNAPSHOT_DIR'],tab+'.png'))
        for w,h in [(1920,1080),(1280,1024)]:
            page.set_viewport_size({'width':w,'height':h})
            b=panel.bounding_box();assert b['x']>=0 and b['y']>=0 and b['x']+b['width']<=w+1 and b['y']+b['height']<=h+1
        page.set_viewport_size({'width':1920,'height':1080})
    page.locator('.admin-sidebar').get_by_role('button',name='Мир и фракции').click()
    page.get_by_role('button',name='Время').click()
    page.get_by_role('button',name='Вернуть автоматическое время').click()
    automatic=page.evaluate("window.__calls.filter(c=>c[0]==='client.regal.admin.submit').at(-1)")
    assert automatic[2:]==['scope','world.time','','{"hour":-1,"minute":-1,"second":-1}',''],automatic
    page.evaluate("q=>window.regalAdminResult(JSON.stringify(q))",{'request':automatic[1],'scope':'scope','actionId':'world.time','code':'confirmation','message':'Проверено','confirmationToken':'auto-quote'})
    page.get_by_role('button',name='Отмена',exact=True).click()
    assert page.evaluate("window.__calls.filter(c=>c[0]==='client.regal.admin.submit').at(-1).at(-1)")==''
    page.evaluate("window.regalAdminSnapshot('null')")
    assert panel.count()==0
    page.evaluate("()=>{window.accountStore.otherStatsData(JSON.stringify({UUID:228,Name:'Preview Target',Login:'MUST_NOT_SHOW',Bank:123456,Sim:654321,LVL:4,EXP:4,Warns:0,TodayTime:120}));window.router.setView('PlayerRegalAdminStats',{uuid:228})}")
    viewer=page.locator('.regal-admin-readonly');viewer.wait_for()
    assert 'Preview Target' in viewer.inner_text() and 'MUST_NOT_SHOW' not in viewer.inner_text() and 'Показать логин' not in viewer.inner_text()
    assert viewer.locator('.regal-stat-overview').count()==1 and viewer.get_by_text('Баланс',exact=True).locator('..').get_by_text('—',exact=True).count()==1
    page.evaluate("window.router.setView('PlayerRegalAdminStats',{uuid:999})")
    assert 'Данные игрока недоступны' in viewer.inner_text() and 'Preview Target' not in viewer.inner_text()
    assert not errors,errors
    print('PASS all five authorized F6 screens at two resolutions, server capability filtering and quote confirmation')
    browser.close()
