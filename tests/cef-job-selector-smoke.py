"""Packaged PlayerJobSelector CEF view; synthetic server levels, no real job changes."""
import json,os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshots=os.environ.get('REGAL_JOB_SNAPSHOT_DIR')
if snapshots:Path(snapshots).mkdir(parents=True,exist_ok=True)
levels={1:0,2:2,3:2,4:1,5:0,6:4,7:3,8:2}
labels=['Электрик','Газонокосильщик','Почтальон','Таксист','Водитель автобуса','Автомеханик','Дальнобойщик','Инкассатор']
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for w,h in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':w,'height':h})
  errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>window.__regalCalls.push(args),invoke:()=>{}};")
  page.goto(URL,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'")
  def open_view(raw,level=0,work=0):
   page.evaluate("(d)=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.charStore.charLVL(d.level);window.charStore.charWorkID(d.work);window.router.setView('PlayerJobSelector',d.raw)}",{'raw':raw,'level':level,'work':work})
   page.locator('#regal-jobselector').wait_for()
  root=page.locator('#regal-jobselector');cards=root.locator('.regal-job-card')
  def calls(event):return page.evaluate("(event)=>window.__regalCalls.filter(a=>a[0]===event)",event)
  open_view(json.dumps(levels))
  assert cards.count()==8
  assert cards.locator('h2').all_inner_texts()==labels
  assert [int(c.get_attribute('data-job-id')) for c in cards.all()]==[1,5,2,3,4,8,6,7]
  assert cards.locator('button:enabled').count()==2
  assert cards.locator('button:disabled').count()==6
  assert root.get_by_text('Уровень 4',exact=True).count()==1
  assert root.get_by_text('Уровень 3',exact=True).count()==1
  assert root.evaluate("e=>getComputedStyle(e).backgroundColor")=='rgba(0, 0, 0, 0)'
  assert root.evaluate("e=>getComputedStyle(e).pointerEvents")=='none'
  page.wait_for_function("Array.from(document.querySelectorAll('#regal-jobselector .regal-job-art img')).every(i=>i.complete&&i.naturalWidth>0)")
  urls=cards.locator('img.regal-job-subject').evaluate_all("imgs=>imgs.map(i=>i.getAttribute('src'))")
  assert len(set(urls))==8 and all('/jobselector/assets/images/' in url or '/inventoryItems/vehicle/' in url for url in urls)
  scenes=cards.locator('img.regal-job-environment').evaluate_all("imgs=>imgs.map(i=>i.getAttribute('src'))")
  assert len(set(scenes))==8 and all('/help/images/' in url for url in scenes)
  assert cards.locator('.regal-job-art').evaluate_all("arts=>new Set(arts.map(a=>a.style.getPropertyValue('--job-tint'))).size===8")
  assert cards.locator('img.regal-job-subject').evaluate_all("imgs=>imgs.every(i=>Number(getComputedStyle(i).zIndex)>Number(getComputedStyle(i.previousElementSibling).zIndex))")

  assert cards.locator('.regal-job-duty').count()==8
  assert cards.locator('.regal-job-pay strong').count()==8
  assert root.get_by_text('Права B',exact=True).count()==3
  assert root.get_by_text('Права C',exact=True).count()==3
  assert cards.locator('img.regal-job-subject:not(.vehicle)').evaluate_all("imgs=>imgs.every(i=>getComputedStyle(i).clipPath.startsWith('polygon('))")
  assert cards.locator('img.electrician,img.postal').evaluate_all("imgs=>imgs.every(i=>{const r=i.getBoundingClientRect(),art=i.parentElement.getBoundingClientRect();return r.top+.142*r.height>art.top+4})"),'character head must not be clipped'

  for id in [1,5,2,3,4,8,6,7]:
   card=root.locator(f'[data-job-id="{id}"]')
   assert card.locator('.regal-job-duty').inner_text()
   assert card.locator('.regal-job-pay strong').inner_text()
   assert card.locator('.regal-job-pay').get_attribute('aria-label').startswith('Оплата:')
   assert card.evaluate("e=>Array.from(e.querySelectorAll('h2,.regal-job-duty,.regal-job-pay,.regal-job-meta,.regal-job-action')).every(x=>x.scrollWidth<=x.clientWidth+1&&x.scrollHeight<=x.clientHeight+1)"),'card text/controls overflow'

  panel=root.locator('.regal-job-panel').bounding_box();assert panel
  assert panel['height']<800,panel # compact layout leaves the world visible
  assert panel['x']>20 and panel['y']>20 and panel['x']+panel['width']<w-20 and panel['y']+panel['height']<h-20,panel
  for card in cards.all():
   b=card.bounding_box();assert b['x']>=panel['x'] and b['x']+b['width']<=panel['x']+panel['width']+1 and b['y']+b['height']<=panel['y']+panel['height']+1,b
   assert card.evaluate("e=>{let h=e.querySelector('h2');return h.scrollWidth<=h.clientWidth+1&&h.scrollHeight<=h.clientHeight+1}")
  assert root.locator('.regal-job-grid').evaluate("e=>e.scrollHeight<=e.clientHeight+1")
  # Screenshot against a known existing game-world help photo only in this local fixture.
  if snapshots:
   page.add_style_tag(content="html,body{background:#111 url('/src/views/player/help/images/gov2.jpg') center/cover no-repeat!important;}")
   page.wait_for_timeout(300)
   page.screenshot(path=str(Path(snapshots)/f'jobs-{w}x{h}.png'))
  root.get_by_role('button',name='Устроиться: Электрик',exact=True).focus();page.keyboard.press('Enter')
  assert calls('selectJob')==[['selectJob',1]]
  assert root.locator('.regal-job-current').count()==0,'no optimistic work assignment'
  root.get_by_role('button',name='Недоступно: Таксист',exact=True).evaluate('b=>b.click()')
  assert calls('selectJob')==[['selectJob',1]]
  page.evaluate("window.charStore.charWorkID(1)")
  root.get_by_role('button',name='Уволиться: Электрик',exact=True).wait_for()
  root.get_by_role('button',name='Уволиться: Электрик',exact=True).click()
  assert calls('selectJob')[-1]==['selectJob',-1]
  page.evaluate("window.charStore.charLVL(4)")
  assert cards.locator('button:enabled').count()==8
  root.get_by_role('button',name='Устроиться: Дальнобойщик',exact=True).click()
  assert calls('selectJob')[-1]==['selectJob',6]
  root.get_by_role('button',name='Закрыть',exact=True).click();assert calls('closeJobMenu')==[['closeJobMenu']]
  page.evaluate("window.router.setHud()");root.wait_for(state='detached')
  open_view('invalid payload')
  assert cards.locator('button:disabled').count()==8
  assert root.get_by_text('Уровень —',exact=True).count()==8
  assert calls('selectJob')==[]
  assert not errors,errors
  print(f'PASS {w}x{h}: actual job selector eight distinct source images, server level gates, live work state, native route and safe invalid state')
  page.close()
 browser.close()
