"""Actual packaged case list/details, real repository catalogue fixture, no purchase."""
import csv,json,os,re
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
repo=Path(__file__).resolve().parents[1]
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8894/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=Path(os.environ['REGAL_CASE_ART_SHOTS']) if os.environ.get('REGAL_CASE_ART_SHOTS') else None
if shots:shots.mkdir(parents=True,exist_ok=True)
clr=['blue','yellow','pink','red','white']
src=(repo/'dotnet/resources/NeptuneEvo/Chars/Models/ItemsInfo.cs').read_text(encoding='utf-8-sig')
ids={name:int(i) for name,i in re.findall(r'\b(\w+)\s*=\s*(-?\d+)\s*,',src)}
src=(repo/'dotnet/resources/NeptuneEvo/Chars/Repository.cs').read_text(encoding='utf-8-sig')
table=(repo/'database/mainconfig.sql').read_text().split('INSERT INTO `roulette` (')[1].split('/*!40000 ALTER TABLE `roulette` ENABLE KEYS */')[0]
configured_cases=json.loads((repo/'settings/rouletteCasesData.json').read_text(encoding='utf-8-sig'))
assert len(configured_cases)==22
cases=[]
for cid in range(22):
 match=re.search(rf'new RouletteCaseData\(ItemId\.Case{cid}, "([^"]+)", (\d+), new List<RouletteItemData>\(\), "([^"]+)", "([^"]+)"\)',src);assert match
 name,price,image,desc=match.groups();cfg=configured_cases[cid]
 assert cfg['ItemId']==ids[f'Case{cid}'] and cfg['Image']==image
 name,price,desc=cfg['Name'],cfg['Price'],cfg['Desc'];items=[]
 for line in table.splitlines():
  if not re.match(rf'^\s*\(\d+, {cid}, ',line):continue
  row=next(csv.reader([line.strip().rstrip(',;')[1:-1]],quotechar="'",escapechar='\\',skipinitialspace=True));assert len(row)==15
  title,detail,img=row[3:6];configured=int(row[13]);data=row[14]
  items.append(dict(title=title+' | '+detail,image=img,color=clr[int(row[10])],itemId=configured or None,data=data))
 cases.append(dict(index=cid,itemId=ids[f'Case{cid}'],price=int(price),name=name,image=image,desc=desc,items=items))
catalog=dict(shopList=[dict(title='Кейсы',image='keys_0',cases=list(range(22)))],caseData=cases)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(15000)
  errors=[];page.on('pageerror',lambda e:errors.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.__cases="+json.dumps(catalog,ensure_ascii=False)+";"+"""window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='client.donate.f2.load')window.listernEvent('donate.f2.result','ready',args[1],1);if(args[0]==='client.donate.roulette.loadCase'){window.__popupCase=Number(args[1]);setTimeout(()=>window.listernEvent('donate.roulette.initCase'),0);}if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;let res;
  if(req.name==='rpc.donate.getPack'||req.name==='rpc.donate.vipLists')res='[]';if(req.name==='rpc.donate.roulette.getList')res=JSON.stringify(window.__cases);if(req.name==='rpc.donate.roulette.getCaseOne')res=JSON.stringify(window.__cases.caseData.find(c=>c.index===window.__popupCase));if(req.name==='rpc.donate.roulette.getCase'){const arg=Array.isArray(req.args)?req.args[0]:req.args;res=JSON.stringify(window.__cases.caseData.find(c=>c.index===arg));}if(res!==undefined)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res})),0);},invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.accountStore.accountRedbucks(100000);window.accountStore.accountUnique('cases_5_0');window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Магазин',exact=True).click()
  nav=page.get_by_role('navigation',name='Разделы магазина')
  nav.get_by_role('button',name='Кейсы',exact=True).click()
  grid=page.locator('.regal-cases-grid');grid.wait_for()
  cards=grid.locator('.regal-case-card')
  assert cards.count()==22
  assert grid.evaluate("e=>getComputedStyle(e).gridTemplateColumns.split(' ').length")== (5 if width>=1400 else 4)
  assert cards.locator('.regal-case-desc').count()==0
  assert cards.evaluate_all("es=>es.every(e=>getComputedStyle(e).backgroundColor==='rgb(7, 7, 7)')")
  assert cards.evaluate_all("es=>es.every(e=>!e.querySelector('.regal-case-price').textContent.includes('Купить за'))")
  assert grid.evaluate('e=>e.scrollWidth<=e.clientWidth+2')
  cover=cards.locator('.regal-case-illustration')
  assert cover.count()==22,'all actual catalogue cases must render their thematic art'
  assert cover.evaluate_all("es=>new Set(es.map(e=>e.dataset.theme)).size===22")
  page.wait_for_function("[...document.querySelectorAll('.regal-case-illustration img.regal-cover-art')].every(e=>e.complete&&e.naturalWidth>0)")
  assert cover.evaluate_all("es=>es.every(e=>e.querySelectorAll('img.regal-cover-art').length===1)")
  assert cover.evaluate_all("es=>new Set(es.map(e=>e.querySelector('img.regal-cover-art').dataset.asset)).size===22")
  assert cover.evaluate_all("es=>es.every(e=>!e.querySelector('.regal-cover-index'))")
  if shots:page.screenshot(path=str(shots/f'list-{width}.png'))
  # Capture every exact visual cell independently from the actual CEF, for
  # optional contact sheet (not a fabricated layout).
  if shots and width==1920:
   for idx in range(22):
    cards.nth(idx).screenshot(path=str(shots/f'card-{idx:02}.png'))
  for cid in range(22):
   case=cases[cid]
   grid.locator('.regal-case-card').filter(has=page.get_by_text(case['name'],exact=True)).click()
   detail=page.locator('.regal-case-detail');detail.wait_for()
   assert detail.locator('h2').inner_text()==case['name']
   illustration=detail.locator('.regal-case-cover .regal-case-illustration')
   assert illustration.count()==1 and illustration.locator('img.regal-cover-art').count()==1
   assert illustration.locator('img.regal-cover-art').get_attribute('data-asset')==case['image']+'.png'
   page.wait_for_function("[...document.querySelectorAll('.regal-case-cover img.regal-cover-art')].every(e=>e.complete&&e.naturalWidth>0)")
   assert detail.evaluate('e=>e.scrollWidth<=e.clientWidth+2')
   if case['price']==0:assert detail.locator('.regal-case-buy').count()==0
   else:assert detail.locator('.regal-case-buy').count()==1
   assert detail.get_by_role('button',name='Открыть кейс',exact=True).count()==1
   if case['price']>0:
    desc=detail.locator('.regal-case-description').bounding_box()
    image=detail.locator('.regal-case-cover').bounding_box()
    purchase=detail.locator('.regal-case-purchase').bounding_box()
    assert desc['x']<image['x']<purchase['x']
   if shots and cid in (0,5,7,10,13,17):
    page.screenshot(path=str(shots/f'detail-{cid}-{width}.png'))
   if cid==5:
    detail.get_by_role('button',name='Открыть кейс',exact=True).click()
    popup=page.locator('#popuponate__roulette');popup.wait_for()
    assert popup.locator('.newdonate__header').inner_text()==case['name']
    assert popup.locator('.newdonate__roulette-count .newdonate__roulette-circle').all_inner_texts()==['1','2','3','5','8']
    assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.donate.roulette.loadCase'&&Number(c[1])===5)")
    page.evaluate("window.router.setPopUp('')")
   detail.get_by_role('button',name='Назад к кейсам').click()
   grid.wait_for()
  nav.get_by_role('button',name='Обзор',exact=True).click()
  offer=page.locator('.regal-store-unique .regal-case-illustration[data-theme=special]')
  offer.wait_for()
  assert offer.locator('img.regal-cover-art').count()==1
  assert not page.evaluate("window.__regalCalls.some(c=>['client.roullete.buy','client.roullete.open'].includes(c[0]))")
  assert not errors,errors
  print(f'PASS {width}×{height} actual imagery: 22 thematic case covers, distinct original transparent illustrations, detail and daily offer, no purchase')
  page.close()
 browser.close()
