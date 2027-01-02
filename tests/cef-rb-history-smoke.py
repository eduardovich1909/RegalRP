"""Actual packaged F2 history CEF. Fixture history ONLY, no real account data."""
import os, json
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8891/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
shots=os.environ.get('REGAL_RB_SHOTS')
if shots:Path(shots).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for w,h in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':w,'height':h});page.set_default_timeout(12000)
  errs=[];page.on('pageerror',lambda e:errs.append(str(e)));page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__historyActor=77;
  const reasons={1:['Ежедневная награда','Награда из кейса','Реферальная награда','Награда подписки','Компенсация','Награда боевого пропуска','Продажа награды из кейса','Изменение баланса'],-1:['Покупка кейса','Смена номера телефона','Покупка VIP','Покупка набора','Покупка одежды','Покупка транспорта','Покупка слота персонажа','Изменение баланса']};
  window.__fixture=(direction)=>Array.from({length:48},(_,i)=>({Id:String((direction===1?900:800)-i),Date:`${String(2-Math.floor(i/24)).padStart(2,'0')}.01.2027 ${String(23-(i%24)).padStart(2,'0')}:14:08`,Amount:(direction===1?[150,250,120,500,200,100,80,400]:[350,1000,1500,499,500,150,500,200])[i%8],Reason:reasons[direction][i%8]}));
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);if(args[0]==='client.donate.f2.load'){window.listernEvent('donate.f2.result','ready',args[1],1);return;}if(args[0]!=='client.regal.rbHistory.load')return;
    const [_,actor,direction,query,cursor,consumer]=args;
    if(actor!==window.__historyActor){window.listernEvent('regal.rbHistory.result',actor,direction,consumer,'error',null);return;}
    let rows=window.__fixture(direction).filter(r=>r.Reason.toLowerCase().includes(query.toLowerCase())||r.Date.includes(query)||String(r.Amount).includes(query));
    if(cursor)rows=rows.slice(rows.findIndex(r=>r.Id===cursor)+1);
    const slice=rows.slice(0,40);window.listernEvent('regal.rbHistory.result',actor,direction,consumer,'ready',{Rows:slice,Next:rows.length>40?slice.at(-1).Id:null,Balance:3250});
  },invoke:()=>{}};""".replace("1:['Ежедневная", "'1':['Ежедневная").replace("],-1:[", "],'-1':["))
  page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.accountStore.accountRedbucks(3250);window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Магазин',exact=True).click();page.get_by_role('button',name='Детализация',exact=True).click()
  root=page.locator('.regal-rb-history');root.wait_for();credit=root.get_by_role('region',name='История: пополнения');debit=root.get_by_role('region',name='История: расходы')
  credit.locator('tbody tr').first.wait_for();assert credit.locator('tbody tr').count()==40 and debit.locator('tbody tr').count()==40
  assert credit.get_by_text('Ежедневная награда',exact=True).count()>0 and debit.get_by_text('Смена номера телефона',exact=True).count()>0
  assert root.evaluate('e=>e.scrollWidth<=e.clientWidth+1');assert all(el.evaluate('e=>e.scrollWidth<=e.clientWidth+1&&getComputedStyle(e).scrollbarWidth===\'none\'') for el in [credit,debit])
  if shots:page.screenshot(path=f'{shots}/history-{w}.png')
  credit.evaluate('e=>e.scrollTop=e.scrollHeight');credit.locator('tbody tr').nth(47).wait_for();assert debit.locator('tbody tr').count()==40
  root.get_by_role('searchbox',name='Поиск: пополнения').fill('реферальная');credit.locator('tbody tr').first.wait_for();assert credit.locator('tbody tr').count()==6;assert debit.locator('tbody tr').count()==40
  root.get_by_role('searchbox',name='Поиск: расходы').fill('не существует');debit.get_by_text('Ничего не найдено').wait_for();assert credit.locator('tbody tr').count()==6
  page.evaluate("window.charStore.charUUID(88)");root.get_by_text('История недоступна').first.wait_for();assert root.locator('tbody tr').count()==0 and root.locator('.regal-rb-balance').count()==0
  page.evaluate("window.__historyActor=88");root.get_by_role('button',name='Повторить').first.click();credit.locator('tbody tr').first.wait_for();assert debit.locator('tbody tr').count()==0
  page.get_by_role('button',name='Обзор',exact=True).click();root.wait_for(state='detached');assert page.evaluate("window.__regalCalls.some(c=>c[0]==='client.regal.rbHistory.close')")
  assert not errs,errs
  print(f'PASS {w}x{h}: actual F2 RB history rows, independently searched sections, wheel paging, hidden scrollbars, scope change, retry, close')
  page.close()
 browser.close()
