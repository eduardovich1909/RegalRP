"""Actual packaged CEF wallpaper session, mocked local RAGE transport only.
A controlled 150 ms wallpaper reply exposes a repeated warm-home fallback.
No live player data, server mutation, or GTA frame-time claim.
"""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
INIT="""window.name='regal-preview';window.__regalCalls=[];
window.__wallpaperNumber=7;window.__wallpaperDelay=150;window.__activeCall=false;
window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
 window.__regalCalls.push(args);
 if(args[0]==='client.phone.settings.wallpaper'){
   window.__wallpaperNumber=Number(String(args[1]).match(/(\\d)\\.svg$/)?.[1]);return;
 }
 if(args[0]!=='__rpc:process')return;
 const req=JSON.parse(args[1]);if(!req.req)return;
 const values={
  'rpc.phone.settings.wallpaper':document.cloud+`img/iphone/wallpapers/${window.__wallpaperNumber}.svg`,
  'rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false}),
  'rpc.phone.settings.isAir':false,'rpc.phone.settings.forbesVisible':false,
  'rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]','rpc.phone.isCall':window.__activeCall,
  'rpc.phone.getComingPhone':JSON.stringify({Name:'Preview Call',Number:1234,Avatar:'',isComing:true,isCall:true}),
  'rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18})
 };
 if(Object.hasOwn(values,req.name)){
  const res=values[req.name];const delay=req.name==='rpc.phone.settings.wallpaper'?window.__wallpaperDelay:0;
  setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res})),delay);
 }
},invoke:()=>{}};"""

def count_reads(page):
 return page.evaluate("window.__regalCalls.filter(x=>x[0]==='__rpc:process'&&JSON.parse(x[1]).name==='rpc.phone.settings.wallpaper').length")

def writes(page):
 return page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.settings.wallpaper').map(x=>x[1])")

def wait_wallpaper(page,selector,number):
 page.wait_for_function("([selector,number])=>document.querySelector(selector)?.style.backgroundImage.endsWith('/'+number+'.svg\")')",arg=[selector,number])

def assert_first_home_frame(page,button_selector,number):
 result=page.evaluate("""async selector=>{
  document.querySelector(selector).click();const start=performance.now();
  let e;while(!(e=document.querySelector('.regal-phone-home'))&&performance.now()-start<1000)await new Promise(r=>requestAnimationFrame(r));
  await new Promise(r=>requestAnimationFrame(r));
  return document.querySelector('.regal-phone-home')?.style.backgroundImage;
 }""",button_selector)
 assert result.endswith('/'+str(number)+'.svg")'),f'first home frame wallpaper fallback: selected {number}, actual {result}'

with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for width,height in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':width,'height':height});errors=[]
  page.on('pageerror',lambda e:errors.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script(INIT);page.goto(URL,wait_until='domcontentloaded',timeout=60000)
  page.wait_for_function("typeof window.router==='object'&&typeof window.hudStore?.isHudNewPhone==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(777);window.charStore.charName('Preview Player');window.__regalCalls=[];window.hudStore.isHudNewPhone(true)")
  page.locator('.regal-phone-lock').wait_for();wait_wallpaper(page,'.regal-phone-lock',7)
  page.wait_for_timeout(550) # Let the existing slide animation finish, independent of wallpaper state.
  assert count_reads(page)==1
  assert_first_home_frame(page,'.regal-lock-unlock',7)
  assert count_reads(page)==1,'unlock must reuse the resolved wallpaper, not read again'
  page.get_by_role('button',name='Настройки',exact=True).click()
  page.locator('.newphone__settings').wait_for()
  assert_first_home_frame(page,'[aria-label="Главный экран телефона"]',7)
  assert count_reads(page)==1,'warm home return must not reread wallpaper'
  page.get_by_role('button',name='Настройки',exact=True).click()
  page.locator('.newphone__settings_element').filter(has_text='Обои').click()
  assert page.get_by_role('button',name='Обои 7',exact=True).get_attribute('aria-pressed')=='true'
  assert count_reads(page)==1,'settings should use the current session value'
  page.get_by_role('button',name='Обои 3',exact=True).click()
  assert writes(page)==[],'preview choice should not save prematurely'
  assert_first_home_frame(page,'[aria-label="Главный экран телефона"]',3)
  assert len(writes(page))==1 and writes(page)[0].endswith('/3.svg'),writes(page)
  assert count_reads(page)==1,'saved wallpaper must not reload on home return'
  # Closing/reopening must obtain fresh preference, not reuse previous instance.
  page.evaluate('window.hudStore.isHudNewPhone(false)');page.locator('#newphone').wait_for(state='detached')
  page.evaluate('window.__wallpaperNumber=2;window.hudStore.isHudNewPhone(true)')
  wait_wallpaper(page,'.regal-phone-lock',2);assert count_reads(page)==2
  # Delayed old actor response cannot replace a current actor response.
  page.evaluate('window.__wallpaperNumber=6;window.__wallpaperDelay=350;window.charStore.charUUID(778)')
  page.wait_for_function("window.__regalCalls.filter(x=>x[0]==='__rpc:process'&&JSON.parse(x[1]).name==='rpc.phone.settings.wallpaper').length===3")
  page.evaluate('window.__wallpaperNumber=4;window.__wallpaperDelay=0;window.charStore.charUUID(779)')
  wait_wallpaper(page,'.regal-phone-lock',4);page.wait_for_timeout(450)
  wait_wallpaper(page,'.regal-phone-lock',4);assert count_reads(page)==4
  assert_first_home_frame(page,'.regal-lock-unlock',4)
  page.get_by_role('button',name='Настройки',exact=True).click()
  page.locator('.newphone__settings_element').filter(has_text='Обои').click()
  page.get_by_role('button',name='Обои 1',exact=True).click()
  # Actor switch while a preference is being edited: old draft must not be sent.
  page.evaluate('window.__wallpaperNumber=5;window.charStore.charUUID(780)')
  page.wait_for_function("document.querySelector('[aria-label=\"Обои 5\"]')?.getAttribute('aria-pressed')==='true'")
  assert_first_home_frame(page,'[aria-label="Главный экран телефона"]',5)
  assert len(writes(page))==1,'stale actor draft was committed'
  # Closing from the wallpaper setting preserves the existing final-choice write.
  page.get_by_role('button',name='Настройки',exact=True).click()
  page.locator('.newphone__settings_element').filter(has_text='Обои').click()
  page.get_by_role('button',name='Обои 6',exact=True).click()
  page.evaluate('window.hudStore.isHudNewPhone(false)');page.locator('#newphone').wait_for(state='detached')
  assert len(writes(page))==2 and writes(page)[-1].endswith('/6.svg'),writes(page)
  # The call view uses the same session snapshot, including direct call entry.
  prior=count_reads(page)
  page.evaluate('window.__activeCall=true;window.hudStore.isHudNewPhone(true)')
  wait_wallpaper(page,'.newphone__background.over-hiden',6)
  page.get_by_text('Preview Call',exact=True).wait_for()
  assert count_reads(page)==prior+1,'call view must not trigger a second read'
  assert not errors,errors
  print(f'PASS {width}x{height}: warm wallpaper first frame, 1 read/session, 1 intentional write, fresh reopen and stale actor isolation')
  page.close()
 browser.close()
