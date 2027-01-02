"""Actual packaged HUD/F2 preview with synthetic server snapshots; no local reward claims."""
import os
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
  state=dict(uuid=77,rewardDay='2027-01-02',activeMilliseconds=7199999,firstClaimed=False,secondClaimed=False,active=True,resetUtc='2027-01-03T03:00:00Z',enabled=True)
  def reward(pinned=True,**changes):
   page.evaluate("data=>window.onlineRewardStore.set(JSON.stringify(data))",dict(state={**state,**changes},pinned=pinned))
  reward()
  daily=page.locator('.regal-online-reward-card');daily.wait_for()
  quest=page.locator('.regal-quest-title');quest.wait_for()
  assert daily.get_by_text('119 / 120 мин',exact=True).count()==1 and daily.get_by_text('119 / 180 мин',exact=True).count()==1
  assert daily.get_by_text('+150 RB',exact=True).count()==1 and daily.get_by_text('+250 RB',exact=True).count()==1
  assert daily.get_by_text('Сброс 06:00 МСК',exact=True).count()==1
  d=daily.bounding_box();q=quest.bounding_box();assert d['y']+d['height']<=q['y']+1, 'daily first & no overlap'
  page.wait_for_timeout(1300);assert daily.get_by_text('119 / 120 мин',exact=True).count()==1, 'no local progress tick'
  page.evaluate('window.hudStore.greenZone(true)')
  zone=page.locator('.regal-zone-pill');zone.wait_for();assert page.locator('.hudevo__greenzone').count()==0
  bounds=zone.bounding_box();assert 0<=bounds['x'] and bounds['x']+bounds['width']<=w and 0<=bounds['y'] and bounds['y']+bounds['height']<=h
  assert zone.evaluate("e=>getComputedStyle(e).boxShadow==='none'&&getComputedStyle(e).borderBottomWidth==='1px'")
  if shots:page.screenshot(path=str(shots/f'hud-{w}.png'))
  reward(activeMilliseconds=7200000,firstClaimed=True,active=False)
  daily.get_by_text('✓ 120 мин',exact=True).wait_for();assert daily.get_by_text('Приостановлено',exact=True).count()==1
  reward(enabled=False);daily.wait_for(state='detached')
  reward(uuid=88);assert daily.count()==0
  reward()
  page.evaluate("window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Задания',exact=True).click();menu=page.locator('.regal-quest-layout')
  menu.get_by_role('button',name='Ежедневная активность',exact=False).click()
  menu.get_by_role('button',name='Открепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.regal.onlineReward.pin'&&x[1]===false)")
  reward(False);menu.get_by_role('button',name='Закрепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.regal.onlineReward.pin'&&x[1]===true)")
  reward(True)
  if shots:page.screenshot(path=str(shots/f'quest-{w}.png'))
  menu.get_by_role('button',name='Почти Вин Дизель',exact=False).click()
  menu.get_by_role('button',name='Открепить',exact=False).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.quest.selectQuest'&&x[1]==='')")
  page.evaluate("window.questStore.selectQuest('');window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1,Status:1,Complete:false}]))")
  menu.get_by_role('button',name='Закрепить',exact=False).wait_for()
  menu.get_by_role('button',name='Построить маршрут',exact=False).click()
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
