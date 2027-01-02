"""Actual built CEF, server fixtures, no live character or funds."""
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
    page.wait_for_function("typeof window.router==='object'&&typeof window.questStore==='object'&&typeof window.gameMenuView==='function'")
    page.evaluate("""window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Kirill Derevtsov');window.charStore.charLVL(0);window.router.updateStatic('PlayerGameMenu');""")
    fixture=Path('src_cef/src/views/games/other/images/bg.png')
    if fixture.exists():page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",base64.b64encode(fixture.read_bytes()).decode())
    shell=page.locator('.regal-character-shell');shell.wait_for(timeout=10000)
    def snap(name):
        out=os.environ.get('REGAL_F2_SUBPAGE_DIR')
        if out: page.screenshot(path=str(Path(out)/(name+'.png')))
    def fits():
        assert page.locator('.regal-character-content').evaluate('e=>e.scrollWidth<=e.clientWidth+2')
    page.evaluate("""window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:0}]));window.questStore.selectQuest('npc_zdobich')""")
    page.get_by_role('button',name='Задания',exact=True).click()
    page.get_by_text('Почти Вин Дизель',exact=True).last.wait_for()
    assert page.locator('.regal-quest-step').count()==3
    assert page.locator('.regal-quest-step.current').count()==1
    assert page.locator('.regal-quest-step-index svg').count()==3
    assert page.locator('.regal-quest-step.current .regal-quest-step-index svg circle').count()==2
    assert '+1 XP' in page.locator('.regal-quest-reward-grid').inner_text()
    assert page.locator('.regal-quest-item').count()==1
    fits();snap('01-quests')
    page.get_by_role('button',name='Маршрут').click()
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.quest.router'&&x[1]==='npc_zdobich')")
    page.get_by_role('button',name='Открепить').click()
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.quest.selectQuest'&&x[1]==='')")
    page.evaluate("window.questStore.init('[]')")
    page.get_by_text('Нет активных заданий',exact=True).wait_for()
    assert page.locator('.regal-quest-action').count()==0
    page.get_by_role('button',name='Награды',exact=True).click()
    items=[250,251,251,250,251,251,250,0]
    rows=[dict(day=i,desc='1 шт.' if i<7 else '1000 RedBucks',type=0 if i<7 else 3,itemId=item,data='0',image=f'cloud/inventoryItems/items/{item}.png' if i<7 else 'cloud/img/roulette/items_5.png',status=1 if i==0 else 3 if i==1 else 4 if i in (2,7) else 0,time=307 if i==2 else 3500,date=['2026-12-28','2026-12-29','2026-12-30','2026-12-31','2027-01-01','2027-01-02','2027-01-03',None][i],required=360 if i<7 else 4200) for i,item in enumerate(items)]
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows)
    page.locator('.regal-reward-grid .reward__element').first.wait_for()
    assert page.locator('.regal-reward-grid .reward__element').count()==7
    assert page.get_by_text('28 декабря — 3 января',exact=True).count()==1
    assert page.get_by_text('Через 05:07:00',exact=True).count()==1
    assert 'Неизвестный ключ' not in page.locator('#rewardslist').inner_text()
    assert page.locator('.regal-calendar-received-art img').count()==1
    assert page.locator('.regal-reward-currency').count()==0 # weekly unclaimed content hidden, even if stale packet supplied it
    assert page.get_by_text('Бонусы за пополнение',exact=True).count()==0
    assert page.get_by_role('progressbar',name='Игровое время за неделю').get_attribute('aria-valuenow')=='700'
    fits();snap('02-rewards')
    rows[2]['status']=2
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows)
    page.get_by_role('button',name='Забрать награду').click()
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.rewardslist.day.take'&&x[1]===2)")
    page.evaluate('window.charStore.charUUID(88)')
    page.get_by_text('Награды пока недоступны',exact=True).wait_for()
    assert page.locator('.regal-reward-grid').count()==0
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows)
    assert page.locator('.regal-reward-grid').count()==0
    page.get_by_role('button',name='Повторить',exact=True).click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rewardslist.day.load').length>=2")
    page.evaluate('window.charStore.charUUID(77)')
    assert page.locator('.regal-reward-grid').count()==0
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows)
    page.get_by_role('button',name='Настройки',exact=True).click()
    page.locator('.regal-settings-layout').wait_for()
    assert page.locator('.sound__element').count()==4
    assert page.locator('.regal-character-sidebar [aria-label="Разделы настроек"] button').count()==6
    assert page.locator('#sound__settings .regal-settings-tabs').count()==0
    fits();snap('03-settings')
    page.locator('.list__element__right').first.click()
    assert page.get_by_text('Стремительный',exact=True).count()==1
    page.get_by_role('button',name='Настройки худа',exact=True).click()
    assert page.get_by_text('Спидометр',exact=True).is_visible()
    page.get_by_role('button',name='Настройки персонажа',exact=True).click()
    page.set_viewport_size({'width':1280,'height':1024});fits()
    page.get_by_role('button',name='Задания',exact=True).click()
    page.evaluate("window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1}]))");fits()
    page.get_by_role('button',name='Награды',exact=True).click()
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows);fits()
    page.set_viewport_size({'width':1187,'height':904});fits()
    page.get_by_role('button',name='Задания',exact=True).click()
    page.evaluate("window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1}]))")
    assert page.locator('.regal-quest-step.done').count()==1
    assert page.locator('.regal-quest-step.done .regal-quest-step-index svg path').count()==1
    fits()
    page.get_by_role('button',name='Награды',exact=True).click()
    page.evaluate("rows=>window.listernEvent('rewardList.day.init',JSON.stringify({actor:77,state:'ready',rows}))",rows);fits()
    assert not errors,errors
    print('PASS actual F2 quest, reward and settings pages; exact bridge actions, live snapshot, 1920, 1280 and 1187 widths')
    browser.close()
