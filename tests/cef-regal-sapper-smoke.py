"""Packaged Sapper visual/interaction regression; locally recorded native calls only."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8893/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=os.environ.get('REGAL_SAPPER_SHOTS')
if shots: Path(shots).mkdir(parents=True,exist_ok=True)
round_id='a'*32
embedded=os.environ.get('REGAL_SAPPER_F2')=='1'

with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height})
  errors=[]
  page.on('pageerror',lambda e:errors.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>window.__regalCalls.push(args),invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000)
  page.wait_for_function("typeof window.router==='object'")
  page.evaluate("window.FadeScreen(false,0);window.accountStore.accountRedbucks(10000)")
  if embedded:
   page.evaluate("window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.router.updateStatic('PlayerGameMenu')")
   page.get_by_role('button',name='Мини-игры',exact=True).click()
   page.locator('.regal-minigames-entry').click()
   assert page.locator('.regal-character-shell').count()==1
  else:
   page.evaluate("window.router.setView('DonateSapper')")
  root=page.locator('#sapper')
  root.wait_for()
  art=root.locator('.regal-sapper-art')
  assert art.count()==1, 'mini-game must render its original thematic illustration'
  page.wait_for_function("document.querySelector('.regal-sapper-art')?.complete&&document.querySelector('.regal-sapper-art').naturalWidth>0")
  if embedded:
   assert root.locator('.regal-sapper-kicker').count()==0, 'F2 already displays section heading'
   assert root.evaluate("e=>{const r=e.getBoundingClientRect(),a=e.closest('.regal-character-content').getBoundingClientRect();return r.left>=a.left&&r.right<=a.right+1&&r.bottom<=a.bottom+1}")
   assert page.locator('.regal-character-content').evaluate('e=>e.scrollWidth<=e.clientWidth+2')
  cells=root.locator('.regal-sapper-cell')
  assert cells.count()==35,'game board must contain 35 accessible cell buttons'
  assert cells.evaluate_all("xs=>xs.every(x=>x.tagName==='BUTTON'&&x.disabled)")
  assert root.locator('.regal-sapper-layout').evaluate("e=>e.scrollWidth<=e.clientWidth+2")
  def receive(state, applied=False):
   page.evaluate("a=>window.events.callEvent('cef.sapper.state',JSON.stringify(a))",{'State':state,'Applied':applied,'Balance':10000})
  def state(progress=0,settled=False,lostrow=-1,revealed=[],payout=0,available=100):
   return dict(Id=round_id,Stake=100,Progress=progress,Settled=settled,LostRow=lostrow,Revealed=revealed,Payout=payout,Available=available)
  receive(None)
  assert cells.evaluate_all("xs=>xs.every(x=>x.disabled)")
  if shots: page.screenshot(path=f'{shots}/ready-{width}.png')
  root.locator('input.rate').fill('100')
  root.get_by_role('button',name='Играть',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.bet'&&x[1]===100&&x[2]==='')")
  assert cells.evaluate_all("xs=>xs.every(x=>x.disabled)")
  receive(state(),True)
  assert cells.evaluate_all("xs=>xs.filter(x=>!x.disabled).length===5")
  cells.nth(2).focus();page.keyboard.press('Enter')
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.pick'&&x[1]==='aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa'&&x[2]===0&&x[3]===2)")
  assert cells.evaluate_all("xs=>xs.every(x=>x.disabled)")
  receive(state(progress=1,revealed=[1],available=110),True)
  assert cells.evaluate_all("xs=>xs.filter(x=>!x.disabled).length===5")
  assert cells.nth(1).get_attribute('aria-label').endswith('мина')
  assert cells.nth(1).locator('img').count()==1, 'revealed mine must render prop sprite'
  page.wait_for_function("document.querySelector('.regal-sapper-mine-art')?.complete&&document.querySelector('.regal-sapper-mine-art').naturalWidth>0")
  assert cells.nth(0).get_attribute('aria-label').endswith('без мины')
  assert root.locator('.regal-sapper-win').inner_text().startswith('110')
  if shots:
   page.wait_for_timeout(200)
   page.screenshot(path=f'{shots}/active-{width}.png')
  root.get_by_role('button',name='Забрать',exact=True).click()
  assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.cashout'&&x[1]==='aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa')")
  receive(state(progress=1,settled=True,revealed=[1],available=110,payout=110),True)
  assert cells.evaluate_all("xs=>xs.every(x=>x.disabled)")
  assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.sapper.end')")
  receive(state(progress=1,settled=True,lostrow=1,revealed=[1,3],available=0),True)
  assert cells.nth(8).get_attribute('aria-label').endswith('мина')
  assert root.get_by_text('Раунд завершён: проигрыш',exact=True).count()==1
  receive(state(progress=1,revealed=[1],available=110))
  count=page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.sapper.cashout').length")
  if embedded:
   root.get_by_role('button',name='Выйти',exact=True).click()
   page.locator('.regal-minigames-entry').wait_for()
   assert page.locator('.regal-character-shell').count()==1
  else:page.evaluate("window.router.setHud()")
  root.wait_for(state='detached')
  assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.sapper.cashout').length")==count+1
  assert not errors,errors
  print(f'PASS {width}×{height} {"F2" if embedded else "standalone"}: board bounds, semantic disabled states, existing stake/pick/cashout protocol, server reveal and loss, scoped close')
  page.close()
 browser.close()
