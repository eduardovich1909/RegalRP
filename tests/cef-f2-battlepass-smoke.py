"""Actual packaged F2 BP page with a scoped native test fixture."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=os.environ.get('REGAL_BP_SHOTS')
if shots:Path(shots).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(12000)
  errors=[];page.on('pageerror',lambda e: errors.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
  const reward=(Id,Type=2,Claimed=false)=>({Id,Type,Count:100,Name:'',ItemId:0,Data:'',Claimed});
  const task=(Id,Name,Text,Exp,Money=0,Available=true)=>({Id,Name,Text,Count:2,MaxCount:5,Exp,Money,Done:false,Claimed:false,Available,Selected:false});
  window.__bpData={Actor:77,Season:4,Level:3,Exp:12,MaxExp:50,MaxLevel:15,Time:60,BonusMinutes:180,BonusExp:2,IsPremium:false,Free:[reward(0,2),reward(1,2,true),{...reward(3,0),ItemId:1,Count:3},{...reward(4,0),ItemId:-9,Count:1},...Array.from({length:10},(_,i)=>reward(i+5))],Premium:[reward(1,3),reward(7,-1),{...reward(9,0),ItemId:-4,Data:'181_1_True',Count:1}],Day:[task(2,'','Пять поездок',12)],Week:[],Missions:[task(9,'Первая миссия','Выполните задачу',2,250,false)]};
  window.__bp={state:'ready',scope:77,data:window.__bpData,claimable:false,busy:false};window.__bpDelay=1500;
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='client.battlepass.f2.claim'){setTimeout(()=>{window.__bpData.Free[0].Claimed=true;window.__bp={state:'ready',scope:77,data:window.__bpData,outcome:'applied',claimable:true,busy:false};window.listernEvent('battlePassF2Snapshot');},100);}if(args[0]==='client.battlepass.f2.load'){window.__bp={...window.__bp,busy:true,claimable:false};setTimeout(()=>{window.__bp={...window.__bp,busy:false,claimable:true};window.listernEvent('battlePassF2Snapshot');},window.__bpDelay);}if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(req.req&&req.name==='rpc.battlepass.f2.snapshot')setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:JSON.stringify(window.__bp)})),0);},invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Боевой пропуск',exact=True).click();bp=page.locator('.regal-bp');bp.get_by_text('Уровень 3',exact=True).wait_for();assert bp.get_by_text('Загрузка боевого пропуска…').count()==0
  sidebar=page.get_by_role('navigation',name='Разделы боевого пропуска');sidebar.wait_for()
  category=page.locator('[data-nav="BattlePass"] .regal-character-nav')
  assert category.get_attribute('aria-expanded')=='true' and sidebar.locator('button').count()==3
  assert category.locator('.regal-nav-label').evaluate('e=>e.scrollWidth<=e.clientWidth+1'),'category label must not truncate'
  assert category.evaluate("e=>getComputedStyle(e,'::before').backgroundColor")=='rgb(114, 174, 242)'
  assert sidebar.get_by_role('button',name='Награды боевого пропуска',exact=True).get_attribute('aria-current')=='page'
  assert bp.locator('.regal-bp-tabs').count()==0
  category.click();assert sidebar.count()==0 and bp.get_by_text('ЗИМНИЙ',exact=True).count()==1
  category.click();sidebar.wait_for()
  assert bp.get_by_text('ЗИМНИЙ',exact=True).count()==1
  assert bp.get_by_text('Сезон 4',exact=True).count()==1
  assert bp.get_by_text('Получено наград',exact=True).count()==1
  assert bp.locator('.regal-bp-ready').evaluate("e=>getComputedStyle(e).backgroundImage.includes('winter-scene.jpg')"), 'Seasonal art not bundled'
  assert bp.locator('.regal-bp-rail').evaluate("e=>getComputedStyle(e).scrollbarWidth==='none'"), 'Visible scrollbar'
  assert bp.get_by_role('button',name='Мой уровень',exact=True).count()==1
  assert bp.get_by_role('button',name='Получить награду',exact=True).is_disabled(),'cached display must not authorize a claim'
  cols=bp.locator('.regal-bp-column');assert cols.count()==14;assert cols.first.locator('.regal-bp-level').inner_text()=='1';assert cols.nth(2).locator('.regal-bp-level').inner_text()=='4'
  assert cols.nth(1).get_by_text('Получено',exact=True).count()==1;assert cols.nth(1).get_by_text('Закрыто',exact=True).count()==1
  cols.nth(2).get_by_text('Аптечка',exact=True).wait_for();page.wait_for_function("Array.from(document.querySelectorAll('.regal-bp-art img')).some(i=>i.complete&&i.naturalWidth>0)")
  cols.nth(3).get_by_text('Бронежилет',exact=True).wait_for();assert bp.get_by_text('Не удалось загрузить боевой пропуск',exact=True).count()==0
  assert cols.nth(2).locator('.regal-bp-reward').first.evaluate("e=>e.querySelector('img').getBoundingClientRect().bottom<=e.querySelector('strong').getBoundingClientRect().top+1"),'Item image overlaps reward label'
  assert bp.get_by_role('button',name='Получить награду',exact=True).count()==1
  claim=bp.get_by_role('button',name='Получить награду',exact=True)
  claim.click();cols.first.get_by_text('Получено',exact=True).wait_for()
  assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.battlepass.f2.claim')")==[['client.battlepass.f2.claim',77,4,0,False]]
  assert bp.get_by_text('Награда получена',exact=True).count()==1
  # A focused reward can scroll the legacy overflow-hidden viewcontainer.
  # The F2 overlay must stay anchored to the viewport even in that state.
  page.evaluate("document.getElementById('viewcontainer').scrollTop=75")
  viewport=page.locator('#box-menu.regal-character-host').bounding_box()
  assert abs(viewport['x'])<=1 and abs(viewport['y'])<=1 and abs(viewport['height']-height)<=1,viewport
  page.evaluate("document.getElementById('viewcontainer').scrollTop=0")

  assert bp.get_by_role('button',name='Получить награду',exact=True).count()==0
  if shots:bp.screenshot(path=f'{shots}/rewards-initial-{width}.png')
  assert bp.get_by_text('12 / 50 BP XP',exact=True).count()==1;assert bp.get_by_text('Подключить премиум',exact=False).count()==0
  assert page.locator('.box-inventory').count()==0
  rail=bp.locator('.regal-bp-rail');rail.hover();page.mouse.wheel(0,440);page.wait_for_function("document.querySelector('.regal-bp-rail').scrollLeft>0")
  assert rail.evaluate('e=>e.scrollWidth>e.clientWidth')
  assert cols.first.locator('.regal-bp-reward').first.evaluate("e=>e.getBoundingClientRect().bottom<=e.nextElementSibling.getBoundingClientRect().top+1"),'Level timeline must sit between reward tracks'
  bp.get_by_role('button',name='Мой уровень',exact=True).click()
  page.wait_for_function("document.querySelector('.regal-bp-level.reached').getBoundingClientRect().left < document.querySelector('.regal-bp-rail').getBoundingClientRect().right")
  if shots:bp.screenshot(path=f'{shots}/rewards-{width}.png')
  sidebar.get_by_role('button',name='Задания боевого пропуска',exact=True).click();bp.get_by_text('Пять поездок',exact=True).wait_for();assert bp.get_by_text('+12 BP XP',exact=True).count()==1
  assert sidebar.get_by_role('button',name='Задания боевого пропуска',exact=True).get_attribute('aria-current')=='page'
  assert bp.get_by_role('progressbar',name='Прогресс задания').get_attribute('aria-valuenow')=='2'
  if shots:bp.screenshot(path=f'{shots}/tasks-{width}.png')
  bp.get_by_role('button',name='Еженедельные',exact=True).click();assert bp.get_by_text('Нет заданий',exact=True).count()==1
  bp.get_by_role('button',name='Ежедневные',exact=True).click();bp.get_by_text('Пять поездок',exact=True).wait_for()
  sidebar.get_by_role('button',name='Сеть заданий боевого пропуска',exact=True).click();bp.get_by_text('Первая миссия',exact=True).wait_for();assert bp.get_by_text('$250 · +2 BP XP',exact=True).count()==1
  assert sidebar.get_by_role('button',name='Сеть заданий боевого пропуска',exact=True).get_attribute('aria-current')=='page'
  bp.locator('.regal-bp-help').hover();assert bp.get_by_text('Выполните задачу',exact=True).is_visible()
  if shots:bp.screenshot(path=f'{shots}/missions-{width}.png')
  page.evaluate("window.charStore.charUUID(88)");bp.get_by_text('Не удалось загрузить боевой пропуск',exact=True).wait_for();assert cols.count()==0
  assert sidebar.get_by_role('button',name='Награды боевого пропуска',exact=True).get_attribute('aria-current')=='page'
  expect(bp.get_by_role('button',name='Повторить',exact=True)).to_be_enabled()
  page.evaluate("window.__bp={state:'ready',scope:88,data:{...window.__bpData,Actor:88},claimable:false,busy:false};window.__bpDelay=15");bp.get_by_role('button',name='Повторить',exact=True).click();bp.get_by_text('Уровень 3',exact=True).wait_for()
  page.get_by_role('button',name='Персонаж',exact=True).click();assert bp.count()==0
  assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.battlepass.f2.cancel')")
  assert not page.evaluate("window.__regalCalls.some(c=>/^client\\.battlepass\\.(take|buy|setMissions)/.test(c[0]))")
  assert not errors,errors
  print(f'PASS {width}x{height}: scoped F2, real track ids/XP, wheel, missions, wrong actor, exact claim mock')
  page.close()
 browser.close()
