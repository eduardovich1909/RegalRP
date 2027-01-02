"""Actual packaged character menu (F2), inventory-only route (I), with mocked native RAGE bridge."""
import os,base64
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
    page.wait_for_function("typeof window.router==='object'&&typeof window.charStore==='object'&&typeof window.gameMenuView==='function'")
    page.evaluate("""window.FadeScreen(false,0);window.router.setHud();
      window.charStore.charData(JSON.stringify({
        UUID:777,Name:'Preview Player',Login:'preview_user',VipLvl:2,VipDate:'2027-01-15',Warns:1,Unwarn:'2027-01-15',
        LVL:5,EXP:16,Gender:true,WorkID:3,Money:1000,BankMoney:24500,Sim:123456,Bank:654321,
        WeddingName:'Нет',CreateDate:'2026-10-10',TodayTime:125,MonthTime:600,YearTime:1400,TotalTime:2500,
        houseId:12,houseCash:'$500 / $1000',houseCopiesHour:'$25',houseType:'Средний класс',housePaid:20,maxcars:3,
        BizId:3,BizCash:'$50 / $1000',BizCopiesHour:'$10',BizPaid:5,
        Summary:{Actor:777,Kills:'16',Deaths:'21',ArrestSeconds:0,PaydayMinutes:19,RegistrationPromo:'preview',PersonalPromo:'fixture',OrganizationName:null},
        Licenses:[1,1,0,0,0,0,0,1,0],jobSkillsInfo:[{name:'Таксист',currentLevel:2,current:200,nextLevel:1000}]
      }));
      window.charStore.charUUID(777);window.charStore.charName('Preview Player');window.charStore.charLVL(5);window.charStore.charEXP(16);window.charStore.charWorkID(3);
      window.charStore.charMoney(1000);window.charStore.charBankMoney(24500);window.charStore.charWanted(2);
      window.router.updateStatic('PlayerGameMenu');
    """)
    shell=page.locator('.regal-character-shell');shell.wait_for(timeout=10000)
    assert 'Preview Player' in shell.inner_text() and 'Таксист' in shell.inner_text()
    assert page.locator('.box-inventory').count()==0
    assert page.locator('.regal-character-nav.active').inner_text()=='Персонаж'
    assert shell.locator('.regal-character-sidebar .regal-stat-tab').count()==5
    assert shell.locator('.regal-character-keys').count()==0
    assert shell.locator('.regal-character-nav svg').count()==8
    assert shell.locator('.regal-character-player svg').count()==1
    assert shell.locator('.regal-character-subnav .regal-stat-tab').first.evaluate("e=>getComputedStyle(e,'::before').content") != 'none'
    group=shell.locator('[data-nav="Stats"] .regal-character-nav')
    assert group.get_attribute('aria-expanded')=='true'
    assert group.evaluate("e=>getComputedStyle(e,'::before').backgroundColor")=='rgb(229, 229, 231)'
    inactive=shell.locator('[data-nav="Quests"] .regal-character-nav')
    assert inactive.evaluate('e=>getComputedStyle(e).color')=='rgb(143, 143, 149)'
    group.click();assert group.get_attribute('aria-expanded')=='false'
    assert shell.locator('#regal-subnav-Stats').count()==0 and shell.locator('.regal-profile-overview').count()==1
    group.click();assert group.get_attribute('aria-expanded')=='true'
    assert shell.locator('#regal-subnav-Stats button').count()==5
    assert shell.locator('.regal-nav-chevron').count()==8

    page.keyboard.press('e');page.keyboard.press('q')
    assert page.locator('.regal-character-nav.active').inner_text()=='Персонаж'
    page.get_by_role('button',name='Задания',exact=True).click()
    page.keyboard.press('q');page.keyboard.press('e')
    assert page.locator('.regal-character-nav.active').inner_text()=='Задания'
    page.get_by_role('button',name='Персонаж',exact=True).click()
    assert 'preview_user' not in shell.inner_text()
    shell.get_by_role('button',name='Показать логин').click()
    assert 'preview_user' in shell.inner_text()
    shell.get_by_role('button',name='Скрыть логин').click()
    assert 'preview_user' not in shell.inner_text()

    balance=page.locator('.regal-profile-metric').filter(has=page.get_by_text('Денежные средства',exact=True))
    assert '25500' in ''.join(filter(str.isdigit,balance.locator('strong').inner_text()))
    page.evaluate('window.charStore.charBankMoney(777777)')
    assert '778777' in ''.join(filter(str.isdigit,balance.locator('strong').inner_text()))
    timing=page.locator('.regal-profile-metric').filter(has=page.get_by_text('До Payday',exact=True))
    assert timing.locator('strong').inner_text()=='19 мин.'
    assert page.locator('.regal-profile-overview').evaluate('e=>getComputedStyle(e).gridTemplateColumns.split(" " ).length')==5
    assert 'До +1 EXP' not in timing.inner_text()
    page.evaluate('window.charStore.passiveXpMilliseconds(3599999)')
    timing.get_by_text('До +1 EXP: 1 мин.',exact=True).wait_for()
    page.evaluate('window.charStore.passiveXpMilliseconds(3600000)')
    assert timing.get_by_text('До +1 EXP: 1 мин.',exact=True).is_visible()
    page.evaluate('window.charStore.passiveXpActive(false)')
    timing.get_by_text('До +1 EXP: 1 мин. (пауза)',exact=True).wait_for()
    if os.environ.get('REGAL_CHARACTER_SNAPSHOT'):
        page.add_style_tag(content="body::after{content:'ТЕСТОВЫЙ ПРЕДПРОСМОТР • ДАННЫЕ УСЛОВНЫЕ';position:fixed;top:12px;left:50%;transform:translateX(-50%);padding:4px 10px;background:#111b;color:#fff;font:600 12px Arial;z-index:99999;pointer-events:none}")
        fixture=Path('src_cef/src/views/games/other/images/bg.png')
        if fixture.exists():page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",base64.b64encode(fixture.read_bytes()).decode())
        page.screenshot(path=os.environ['REGAL_CHARACTER_SNAPSHOT'])
    tab=page.get_by_role('button',name='Статистика',exact=True)
    tab.focus();page.keyboard.down('Enter');assert tab.get_attribute('aria-current')!='page'
    page.keyboard.up('Enter');assert tab.get_attribute('aria-current')=='page'
    overview=shell.locator('.regal-stat-overview')
    assert overview.locator('.regal-stat-metric').count()==12
    labels=overview.locator('.regal-stat-metric .regal-stat-label').all_inner_texts()
    assert labels==['Баланс','Уровень','До +1 EXP','Заработано','Потрачено','Время в игре','Дата регистрации','Промокод','Розыск','Предупреждения','Убийства','Текущий срок ареста'],labels
    assert overview.evaluate('e=>getComputedStyle(e).gridTemplateColumns.split(" ").length')==5
    assert page.locator('#box-menu').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(11, 13, 18, 0.64)'
    assert shell.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
    assert shell.locator('.regal-character-main').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(0, 0, 0, 0)'
    assert shell.locator('.regal-character-sidebar').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(0, 0, 0, 0)'
    assert tab.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(19, 19, 21)'
    assert tab.evaluate('e=>getComputedStyle(e).color')=='rgb(245, 245, 246)'
    cards=overview.locator('.regal-stat-metric')
    assert cards.first.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(7, 7, 7)'
    assert ''.join(filter(str.isdigit,cards.nth(0).locator('strong').inner_text()))=='778777'
    page.evaluate('window.charStore.charMoney(2500)')
    assert ''.join(filter(str.isdigit,cards.nth(0).locator('strong').inner_text()))=='780277'
    assert cards.nth(1).locator('.regal-stat-progress-track span').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(255, 255, 255)'
    assert cards.nth(3).locator('strong').inner_text()=='—' and cards.nth(4).locator('strong').inner_text()=='—'
    assert cards.nth(5).locator('strong').inner_text()=='2 ч. 5 мин.'
    for card in (cards.nth(3),cards.nth(4),cards.nth(5)):
        assert card.locator('.regal-stat-periods button').count()==5
        assert card.get_by_role('button',name='День',exact=True).get_attribute('aria-pressed')=='true'
    cards.nth(3).get_by_role('button',name='Месяц',exact=True).click()
    assert cards.nth(3).get_by_role('button',name='Месяц',exact=True).get_attribute('aria-pressed')=='true'
    assert cards.nth(4).get_by_role('button',name='День',exact=True).get_attribute('aria-pressed')=='true'
    assert cards.nth(5).get_by_role('button',name='День',exact=True).get_attribute('aria-pressed')=='true'
    cards.nth(5).get_by_role('button',name='Неделя',exact=True).click()
    assert cards.nth(5).locator('strong').inner_text()=='—'
    page.evaluate("window.charStore.updateNameWithJSON('WeekTime',JSON.stringify(180))")
    assert cards.nth(5).locator('strong').inner_text()=='3 ч. 0 мин.'
    cards.nth(5).get_by_role('button',name='Месяц',exact=True).click()
    assert cards.nth(5).locator('strong').inner_text()=='10 ч. 0 мин.'
    assert cards.nth(5).get_by_role('button',name='Месяц',exact=True).evaluate('e=>getComputedStyle(e).color')=='rgb(255, 255, 255)'
    assert cards.nth(7).locator('strong').inner_text()=='preview'
    assert cards.nth(10).locator('strong').inner_text()=='16' and '21' in cards.nth(10).locator('small').inner_text()
    assert cards.nth(11).locator('strong').inner_text()=='Нет'
    assert cards.nth(8).locator('strong').inner_text()=='2' and cards.nth(9).locator('strong').inner_text()=='1'
    if os.environ.get('REGAL_F2_STATS_SNAPSHOT'):page.screenshot(path=os.environ['REGAL_F2_STATS_SNAPSHOT'])
    page.set_viewport_size({'width':1280,'height':1024})
    assert overview.evaluate('e=>e.scrollWidth<=e.clientWidth+2')
    assert overview.locator('.regal-stat-metric').count()==12
    assert overview.evaluate('e=>getComputedStyle(e).gridTemplateColumns.split(" " ).length')==5
    for card in cards.all():assert card.evaluate('e=>e.scrollWidth<=e.clientWidth+2&&e.scrollHeight<=e.clientHeight+2')
    if os.environ.get('REGAL_F2_STATS_SNAPSHOT_1280'):page.screenshot(path=os.environ['REGAL_F2_STATS_SNAPSHOT_1280'])
    page.get_by_role('button',name='Основное',exact=True).click()
    if os.environ.get('REGAL_F2_OVERVIEW_SNAPSHOT_1280'):page.screenshot(path=os.environ['REGAL_F2_OVERVIEW_SNAPSHOT_1280'])
    page.set_viewport_size({'width':1920,'height':1080})
    page.get_by_role('button',name='Имущество',exact=True).click()
    assert '#12' in shell.inner_text() and 'Гаражных мест' in shell.inner_text()
    page.evaluate("window.charStore.updateNameWithJSON('housePaid','null');window.charStore.updateNameWithJSON('houseCopiesHour',JSON.stringify('$0'));window.charStore.updateNameWithJSON('BizPaid','null');window.charStore.updateNameWithJSON('BizCash','null')")
    shell.get_by_text('Не начисляется',exact=True).wait_for()
    assert 'null ч.' not in shell.inner_text() and 'undefined ч.' not in shell.inner_text()

    page.get_by_role('button',name='Навыки',exact=True).click()
    assert '200 / 1000' in shell.inner_text()
    page.get_by_role('button',name='Лицензии',exact=True).click()
    assert page.locator('.regal-license-button').count()==9
    page.locator('.regal-license-button').nth(1).click()
    assert 'Лицензия на легковой транспорт' in page.locator('.regal-license-description').inner_text()
    page.evaluate("window.gameMenuView('Settings')")
    assert page.locator('#sound__settings').is_visible()
    page.evaluate("window.gameMenuView('Stats');window.router.updateStatic('PlayerInventory')")
    page.locator('.box-inventory').wait_for(timeout=10000)
    assert page.locator('.regal-character-shell').count()==0
    assert page.locator('#box-menu.regal-inventory-host').is_visible()
    page.evaluate("window.router.setHud()")
    assert page.locator('.box-inventory').count()==0
    page.evaluate("window.router.updateStatic('PlayerGameMenu')")
    shell.wait_for()
    assert page.locator('.regal-character-nav.active').inner_text()=='Персонаж'
    page.set_viewport_size({'width':1280,'height':1024})
    bounds=shell.bounding_box()
    assert bounds['x']>=0 and bounds['y']>=0 and bounds['x']+bounds['width']<=1281 and bounds['y']+bounds['height']<=1025,bounds
    if os.environ.get('REGAL_CHARACTER_SNAPSHOT_1280'):
        page.screenshot(path=os.environ['REGAL_CHARACTER_SNAPSHOT_1280'])
    page.locator('.regal-character-close').click()
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='escape')")
    assert not errors,errors
    print('PASS actual F2 profile: server/stores, banking, XP, property, skills, licenses, settings, keyboard release and isolated inventory route')
    browser.close()
