"""Actual packaged HUD/F2 preview with synthetic server snapshots; no local reward claims."""
import os,base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=Path(os.environ['REGAL_REWARD_SHOTS']) if os.environ.get('REGAL_REWARD_SHOTS') else None
if shots:shots.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for w,h in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':w,'height':h});errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__regalCalls.push(x),invoke:()=>{}};")
  page.goto(url,wait_until='domcontentloaded',timeout=60000)
  page.wait_for_function("typeof window.onlineRewardStore==='object'&&typeof window.questStore==='object'&&typeof window.router==='object'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true);window.hudStore.isPlayer(true);window.hudStore.isHelp(true);window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.keysStore.updateName(63,113);window.questStore.selectQuest('npc_zdobich');window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1,Status:1,Complete:false}]));")
  state=dict(uuid=77,rewardDay='2027-01-02',activeMilliseconds=7140000,firstClaimed=False,secondClaimed=False,active=True,resetUtc='2027-01-03T03:00:00Z',enabled=True)
  def reward(pinned=True,**changes):
   page.evaluate("data=>window.onlineRewardStore.set(JSON.stringify(data))",dict(state={**state,**changes},pinned=pinned))
  reward()
  daily=page.locator('.regal-online-reward-card');daily.wait_for()
  quest=page.locator('.regal-quest-title');quest.wait_for()
  assert daily.get_by_text('Бесплатная награда',exact=True).count()==1
  assert daily.get_by_text('0/2',exact=True).count()==1
  assert daily.locator('.regal-online-reward-amount').inner_text().strip()=='+150 RC'
  assert daily.locator('img[data-currency-icon=coin]').count()==1, "HUD reward must display the actual Platinum coin"
  assert daily.locator('img[data-currency-icon=coin]').evaluate("e=>e.getBoundingClientRect().width>=16&&e.complete&&e.naturalWidth===512&&e.src.includes('platinum-coin.png')")
  assert daily.get_by_text('01:00',exact=True).count()==1
  assert daily.get_by_text('+250 RC',exact=True).count()==0
  assert daily.get_attribute('title')=='Сброс 06:00 МСК'
  assert daily.locator('[role=progressbar]').count()==0
  assert daily.bounding_box()['height']<=85
  d=daily.bounding_box();q=quest.bounding_box();assert d['y']+d['height']<=q['y']+1, 'daily first & no overlap'
  page.wait_for_timeout(1300);assert daily.get_by_text('01:00',exact=True).count()==1, 'no local progress tick'
  # Native getMinimapAnchor real ratios: normal, expanded, hidden.
  page.evaluate("([w,h])=>{window.hud.updateSafeZone(w,h,.96,w/h);window.hud.updateMapWidth(w/(4*(w/h)));}",[w,h])
  page.evaluate('window.hudStore.greenZone(true)')
  zone=page.locator('.regal-zone-pill');zone.wait_for();assert page.locator('.hudevo__greenzone').count()==0
  bounds=zone.bounding_box();assert 0<=bounds['x'] and bounds['x']+bounds['width']<=w and 0<=bounds['y'] and bounds['y']+bounds['height']<=h
  assert zone.evaluate("e=>getComputedStyle(e).boxShadow==='none'&&getComputedStyle(e).borderBottomWidth==='1px'")
  assert zone.evaluate("e=>e.parentElement.classList.contains('hudevo__map')")
  def assert_above_map():
   z=zone.bounding_box(); m=page.locator('.hudevo__map').bounding_box(); money=page.locator('.hudevo__placetime').bounding_box()
   assert m['height']>=h/5.674-1 and m['width']>0
   assert abs(z['x']-m['x'])<=1 and z['y']+z['height']<=m['y']-5
   assert z['x']+z['width']<=money['x'] or z['y']+z['height']<=money['y'], 'zone/money overlap'
  assert_above_map()
  regular_top=zone.bounding_box()['y']
  page.evaluate("([w,h])=>window.hud.updateMapWidth(w/(2.53*(w/h)))",[w,h])
  assert_above_map();assert zone.bounding_box()['y']<regular_top
  page.evaluate("window.hud.updateMapWidth(0)");zone.wait_for(state='detached')
  page.evaluate("([w,h])=>window.hud.updateMapWidth(w/(4*(w/h)))",[w,h]);zone.wait_for()
  page.evaluate("window.charStore.charUUID(88)");zone.wait_for(state='detached')
  page.evaluate("window.charStore.charUUID(0)");zone.wait_for(state='detached')
  page.evaluate("window.hudStore.greenZone(true)");assert zone.count()==0
  page.evaluate("window.charStore.charUUID(77)");zone.wait_for(state='detached')
  page.evaluate("window.hudStore.greenZone(true)");zone.wait_for();assert_above_map()
  assert daily.evaluate("e=>getComputedStyle(e).backgroundImage") != quest.evaluate("e=>getComputedStyle(e).backgroundImage")
  stack=page.locator('.hudevo__quests').bounding_box(); hints=page.locator('.regal-key-hints').bounding_box()
  assert hints['y'] >= stack['y']+stack['height']+8, 'key hints overlap pinned quests'
  if shots:
   # Presentation fixture only: use existing project game/radar art, not live GTA.
   page.evaluate("""()=>{window.keysStore.updateName(62,114);window.keysStore.updateName(12,73);window.keysStore.updateName(9,69);window.keysStore.updateName(30,38);window.charStore.charMoney(2450);window.charStore.charBankMoney(38500);window.hudStore.worldWeather('CLEAR');}""")
   page.add_style_tag(content="""#hudevo.regal-game-hud{background-image:url('/src/views/player/help/images/lawn.jpg')!important;background-size:cover!important;background-position:center!important}#hudevo.regal-game-hud .hudevo__map{background:#121718 url('/src/views/player/hudevo/phonenew/components/map/map2.jpg') 47% 60%/1200px auto no-repeat;outline:1px solid #ffffff50}body::after{content:'ТЕСТОВЫЙ ПРЕДПРОСМОТР • КАРТА УСЛОВНАЯ';position:fixed;top:12px;left:50%;transform:translateX(-50%);padding:4px 10px;background:#111b;color:#fff;font:600 12px Arial;z-index:99999;pointer-events:none}""")
   page.wait_for_timeout(500)
   page.screenshot(path=str(shots/f'hud-{w}.png'))
  reward(activeMilliseconds=7200000,firstClaimed=True,active=False)
  daily.get_by_text('1/2',exact=True).wait_for()
  assert daily.locator('.regal-online-reward-amount').inner_text().strip()=='+250 RC'
  assert daily.get_by_text('1:00:00',exact=True).count()==1 and daily.get_by_text('Пауза',exact=True).count()==1
  page.wait_for_timeout(1100);assert daily.get_by_text('1:00:00',exact=True).count()==1
  reward(activeMilliseconds=10800000,firstClaimed=True,secondClaimed=False,active=True)
  assert daily.get_by_text('00:00',exact=True).count()==1 and daily.get_by_text('Ожидается',exact=True).count()==1
  assert daily.get_by_text('1/2',exact=True).count()==1
  reward(activeMilliseconds=10800000,firstClaimed=True,secondClaimed=True,active=False)
  daily.get_by_text('2/2',exact=True).wait_for()
  assert daily.locator('.regal-online-reward-amount').inner_text().strip()=='+400 RC'
  assert daily.get_by_text('Получено',exact=True).count()==1 and daily.locator('.regal-online-reward-countdown').count()==0
  reward(activeMilliseconds=0,rewardDay='2027-01-03',resetUtc='2027-01-04T03:00:00Z')
  daily.get_by_text('2:00:00',exact=True).wait_for();assert daily.get_by_text('0/2',exact=True).count()==1
  reward(enabled=False);daily.wait_for(state='detached')
  reward(uuid=88);assert daily.count()==0
  reward()
  page.evaluate("window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Задания',exact=True).click();menu=page.locator('.regal-quest-layout')
  daily_card=menu.locator('section[aria-label="Ежедневная активность"]');story_card=menu.locator('.regal-quest-card')
  assert daily_card.bounding_box()['x']<story_card.bounding_box()['x']
  daily_card.get_by_role('button',name='Открепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.regal.onlineReward.pin'&&x[1]===false)")
  reward(False);daily_card.get_by_role('button',name='Закрепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.regal.onlineReward.pin'&&x[1]===true)")
  reward(True)
  if shots:
   fixture=Path('src_cef/src/views/games/other/images/bg.png')
   if fixture.exists():page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",base64.b64encode(fixture.read_bytes()).decode())
   page.add_style_tag(content="body::after{content:'ТЕСТОВЫЙ ПРЕДПРОСМОТР • ДАННЫЕ УСЛОВНЫЕ'!important}")
   page.screenshot(path=str(shots/f'quest-{w}.png'))
  story_card.get_by_role('button',name='Открепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.quest.selectQuest'&&x[1]==='')")
  page.evaluate("window.questStore.selectQuest('');window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1,Status:1,Complete:false}]))")
  story_card.get_by_role('button',name='Закрепить',exact=False).wait_for()
  story_card.get_by_role('button',name='Маршрут',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.quest.router'&&x[1]==='npc_zdobich')")
  page.evaluate("window.router.setHud()")
  daily.wait_for();quest.wait_for(state='detached')
  reward(False);daily.wait_for(state='detached')
  page.evaluate("window.hudStore.greenZone(false);window.questStore.reset();window.onlineRewardStore.set('null')")
  zone.wait_for(state='detached')
  assert not errors,errors
  print(f'PASS {w}x{h}: daily first, no local ticks, confirmed claim bits, actual green zone, persisted toggle events, story unpin and independent route')
  page.close()
 browser.close()
