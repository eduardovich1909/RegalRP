"""Packaged CEF, read-only catalogue fixture from repo's actual configured rows; no live purchases."""
import csv,json,os,re
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=Path(os.environ['REGAL_CASE_SHOTS']) if os.environ.get('REGAL_CASE_SHOTS') else None
if shots:shots.mkdir(parents=True,exist_ok=True)
clr=['blue','yellow','pink','red','white']
enum_source=(root/'dotnet/resources/NeptuneEvo/Chars/Models/ItemsInfo.cs').read_text(encoding='utf-8-sig')
ids={name:int(i) for name,i in re.findall(r'\b(\w+)\s*=\s*(-?\d+)\s*,',enum_source)}
repository=(root/'dotnet/resources/NeptuneEvo/Chars/Repository.cs').read_text(encoding='utf-8-sig')
table=(root/'database/mainconfig.sql').read_text().split('INSERT INTO `roulette` (')[1].split('/*!40000 ALTER TABLE `roulette` ENABLE KEYS */')[0]
cases=[]
for cid in (0,5):
 match=re.search(rf'new RouletteCaseData\(ItemId\.Case{cid}, "([^"]+)", (\d+), new List<RouletteItemData>\(\), "([^"]+)", "([^"]+)"\)',repository)
 assert match
 name,price,image,desc=match.groups();rows=[]
 for line in table.splitlines():
  if not re.match(rf'^\s*\(\d+, {cid}, ',line):continue
  row=next(csv.reader([line.strip().rstrip(',;')[1:-1]],quotechar="'",escapechar='\\',skipinitialspace=True));assert len(row)==15,row
  title,detail,img=row[3:6];configured=int(row[13]);data=row[14]
  rows.append(dict(title=title+' | '+detail,image=img,color=clr[int(row[10])],itemId=configured or None,data=data))
 assert rows
 cases.append(dict(index=cid,itemId=ids[f'Case{cid}'],price=int(price),name=name,image=image,desc=desc,items=rows))
catalog=dict(shopList=[dict(title='Кейсы',image='keys_0',cases=[0,5])],caseData=cases)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(15000)
  errs=[];page.on('pageerror',lambda e:errs.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.__cases="+json.dumps(catalog,ensure_ascii=False)+";"+"""window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='client.donate.f2.load')window.listernEvent('donate.f2.result','ready',args[1],1);if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;let res;
   if(req.name==='rpc.donate.getPack'||req.name==='rpc.donate.vipLists')res='[]';if(req.name==='rpc.donate.roulette.getList')res=JSON.stringify(window.__cases);if(req.name==='rpc.donate.roulette.getCase'){const arg=Array.isArray(req.args)?req.args[0]:req.args;res=JSON.stringify(window.__cases.caseData.find(c=>c.index===arg));}if(res!==undefined)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res})),0);},invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.accountStore.accountRedbucks(100000);window.accountStore.accountUnique('cases_5_0');window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Магазин',exact=True).click()
  nav=page.get_by_role('navigation',name='Разделы магазина');nav.get_by_role('button',name='Кейсы',exact=True).click()
  for idx,case in enumerate(cases):
   page.locator('.regal-case-card').filter(has_text=case['name']).click()
   detail=page.locator('.regal-case-detail');detail.wait_for()
   assert detail.locator('h2').inner_text()==case['name']
   assert detail.locator('.regal-case-cover .regal-case-symbol').count()==1
   assert detail.locator('.regal-case-reward').count()==len(case['items'])
   assert detail.evaluate('e=>e.scrollWidth<=e.clientWidth+2'),f'{width}: detail overflow'
   assert detail.locator('.regal-case-reward').filter(has_text='VIP').locator('.regal-reward-illustration,.regal-reward-render').count()>0
   assert detail.locator('.regal-case-reward').filter(has_text='VIP').locator('.roulette-element__img').count()==0
   assert detail.locator('.regal-reward-illustration,.regal-reward-render').count()>0
   color=detail.locator('[data-rarity=blue] .regal-case-rarity-mark').first.evaluate('e=>getComputedStyle(e).backgroundColor');assert color=='rgb(75, 157, 199)',color
   # Backend catalogue still provides legacy RedBucks; only render label/art changes.
   rc_rows=[r for r in case['items'] if r['title'].split(' | ',1)[0]=='RedBucks']
   if rc_rows:
    coins=detail.locator('.regal-case-reward').filter(has_text='Regal Coins').locator('img[data-currency-icon=art][data-kind=rb]')
    assert coins.count()==len(rc_rows)
    assert coins.evaluate_all("es=>es.every(e=>e.src.includes('platinum-coin.png')&&e.complete&&e.naturalWidth===512)")
    assert detail.locator('.regal-case-reward').filter(has_text='Regal Coins').count()==len(rc_rows)
   if idx==0:
    assert detail.get_by_text('Бесплатный',exact=True).count()==1 and detail.locator('.regal-case-buy').count()==0
    for title,id in [('Маска',-1),('Бронежилет',-9),('Аптечка',1)]:
     assert f'inventoryItems/items/{id}.png' in detail.locator('.regal-case-reward').filter(has_text=title).locator('.roulette-element__img').get_attribute('style')
   else:
    assert detail.get_by_role('button',name='Купить за 349 RC').count()==1
    coin=detail.get_by_role('button',name='Купить за 349 RC').locator('img[data-currency-icon=coin]');assert coin.count()==1, 'price must use the actual Platinum coin'
    assert coin.evaluate("e=>e.getBoundingClientRect().width>=16&&e.complete&&e.naturalWidth===512&&e.src.includes('platinum-coin.png')")
    detail.get_by_role('button',name='2',exact=True).click()
    assert detail.get_by_role('button',name='Купить за 699 RC').count()==1
    detail.get_by_role('button',name='1',exact=True).click()
    assert detail.locator('[data-kind=license-heli]').count()==1
    assert detail.locator('[data-kind=license-plane]').count()==1
    assert detail.locator('[data-kind=license-medic]').count()==1
    coupon=detail.locator('.regal-case-reward').filter(has_text='Buffalo2');assert coupon.locator('.regal-coupon-model').inner_text().lower()=='купон' and coupon.locator('.regal-coupon-model').get_attribute('title')=='Купон на транспорт: Buffalo2';assert coupon.locator('img[data-kind=coupon]').count()==1
    assert detail.locator('.regal-case-reward').filter(has_text='FlareGun').locator('img[data-kind=flare]').count()==1
    assert detail.locator('img.regal-reward-render').count()==21
    assert detail.locator('img.regal-reward-render').evaluate_all("es=>new Set(es.map(e=>e.dataset.kind)).size===14")
    page.wait_for_function("[...document.querySelectorAll('img.regal-reward-render')].every(e=>e.complete&&e.naturalWidth>0)")
    assert detail.locator('.regal-case-reward').filter(has_text='FlareGun').get_by_text('Нет изображения').count()==0
    last=detail.locator('.regal-case-reward').last.bounding_box();shell=page.locator('.regal-character-shell').bounding_box();assert last['y']+last['height']<=shell['y']+shell['height'], 'paid contents clipped at tested viewport'
   if shots:page.screenshot(path=str(shots/f'{"free" if idx==0 else "paid"}-{width}.png'))
   detail.get_by_role('button',name='Назад к кейсам').click()
  assert not page.evaluate("window.__regalCalls.some(c=>c[0]==='client.roullete.buy')"),'preview sent a purchase'
  assert not errs,errs
  print(f'PASS {width}x{height}: same detail/card layout, exact repo case rows, semantic VIP, signed inventory, 349/699 RC and no purchase')
  page.close()
 browser.close()
