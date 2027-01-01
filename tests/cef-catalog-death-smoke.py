"""Actual built CEF, synthetic data and mocked RAGE events; no game actions."""
import os,base64,json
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
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__regalCalls.push(x),invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud()")
    fixture=Path('src_cef/src/views/games/other/images/bg.png')
    if fixture.exists():page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",base64.b64encode(fixture.read_bytes()).decode())
    houses=[[i,0,60000 if i in (107,108) else 25000,'$25',1] for i in [101,102,103,104,107,108,109,110,111,112,113,114]]+[[201,1,100000,'$50',2]]
    businesses=[[1,0,500000,'$250'],[2,1,1500000,'$500']]
    def snap(name):
        out=os.environ.get('REGAL_F2_SUBPAGE_DIR')
        if out: page.screenshot(path=str(Path(out)/(name+'.png')))
    page.evaluate("v=>window.router.setView('HouseRielt',v)",dict(buyPrice=5000,houseData=json.dumps(houses),allHouse=1011,businessData=json.dumps(businesses),allBusiness=108))
    root=page.locator('.regal-realty');root.wait_for()
    cards=root.locator('.regal-realty-card')
    assert cards.count()==12
    assert root.evaluate("e=>getComputedStyle(e).backgroundColor") == 'rgba(11, 13, 18, 0.64)'
    assert len(root.locator('.regal-realty-grid').evaluate("e=>getComputedStyle(e).gridTemplateColumns.split(' ')"))==4
    assert root.locator('.regal-realty-grid').evaluate('e=>e.scrollHeight>e.clientHeight')
    assert root.get_by_role('button',name='Трейлер',exact=True).get_attribute('aria-pressed')=='true'
    assert root.get_by_role('button',name='Дома',exact=True).get_attribute('aria-pressed')=='true'
    assert root.get_by_role('button',name='Парковка',exact=True).count()==0
    assert 'В продаже' not in root.inner_text()
    snap('04-realty')
    root.get_by_role('button',name='Эконом',exact=True).click();assert cards.count()==13
    root.get_by_role('button',name='Трейлер',exact=True).click();assert cards.count()==1
    cards.first.click();assert root.get_by_text('Стоимость сведений',exact=True).count()==1
    assert '$ 10 000' in root.locator('.regal-realty-fee').inner_text()
    assert root.locator('.regal-realty-detail h2').inner_text()=='Дом №201'
    assert '$ 100 000' in root.locator('.regal-realty-price').inner_text()
    assert 'Налоги' in root.locator('.regal-realty-detail dl').inner_text()
    assert '$ 50' in root.locator('.regal-realty-detail dl').inner_text()
    assert 'а не покупка дома' in root.locator('.regal-realty-fee').inner_text()
    snap('04-realty-detail')
    page.evaluate('window.__regalCalls=[]')
    root.get_by_role('button',name='Получить сведения').focus()
    page.keyboard.press('Enter')
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rieltagency.buy')")==[['client.rieltagency.buy',201,0]]
    root.get_by_role('button',name='Вернуться к списку').click()
    assert root.get_by_role('button',name='Эконом',exact=True).get_attribute('aria-pressed')=='true'
    assert cards.count()==1
    root.get_by_role('button',name='Бизнесы').click();assert cards.count()==2
    cards.first.click()
    assert '$ 5 000' in root.locator('.regal-realty-fee').inner_text()
    assert 'а не покупка бизнеса' in root.locator('.regal-realty-fee').inner_text()
    assert root.locator('.regal-realty-detail h2').inner_text()=='Бизнес №1'
    page.evaluate('window.__regalCalls=[]');root.get_by_role('button',name='Получить сведения').click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rieltagency.buy')")==[['client.rieltagency.buy',1,1]]
    page.set_viewport_size({'width':1249,'height':930})
    assert root.locator('.regal-realty-panel').evaluate('e=>e.scrollWidth<=e.clientWidth+2')
    page.evaluate("window.router.setHud();window.router.setPopUp('PopupDeath',{title:'Подтверждение',text:'Вы хотите вызвать медиков? 0 рядом.'})")
    popup=page.locator('.regal-unconscious');popup.wait_for()
    assert popup.get_by_role('button').count()==3
    page.set_viewport_size({'width':1920,'height':1080});snap('05-unconscious')
    for index,name in enumerate(['Подождать','Вызвать EMS','В больницу'],1):
        page.evaluate('window.__regalCalls=[]');popup.get_by_role('button',name=name).click()
        assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client:OnHospitalDialogCallback')")==[['client:OnHospitalDialogCallback',index]]
    page.set_viewport_size({'width':1267,'height':993})
    assert popup.locator('.regal-unconscious-panel').evaluate('e=>e.scrollWidth<=e.clientWidth+2')
    assert not errors,errors
    print('PASS actual realty catalog filters, exact paid information actions, and all 3 unconscious options')
    browser.close()
