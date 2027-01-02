"""Actual packaged F2 family/faction switch, with mocked RAGE transport."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
 for w,h in [(1920,1080),(1280,1024)]:
  page=browser.new_page(viewport={'width':w,'height':h});page.set_default_timeout(6000)
  errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
  page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
  page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__heldRanks=[];
  window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);
    if(args[0]==='client.org.main.mainLoad'||args[0]==='client.frac.main.mainLoad'){
      const name=args[0].includes('.org.')?'Family fixture':'Faction fixture';
      setTimeout(()=>{window.listernEvent('table.online',JSON.stringify({online:1,offline:0,all:1}));window.listernEvent('table.tableInfo',JSON.stringify({name}));window.listernEvent('table.mainInit');},0);
    }
    if(args[0]!=='__rpc:process')return;const req=JSON.parse(args[1]);if(!req.req)return;
    if(/^rpc\\.(org|frac)\\.main\\./.test(req.name)){
      let res='{}';if(req.name.endsWith('getRanks')){window.__heldRanks.push(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:JSON.stringify([{id:1,name:'Member'}])})));return;}if(req.name.endsWith('getSettings'))res=JSON.stringify({invite:true,isLeader:true});
      if(req.name.endsWith('isLog')||req.name.endsWith('isOrgUpgrate'))res=false;
      if(req.name.endsWith('getLogs'))res='[]';
      setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res})),0);
    }
  },invoke:()=>{}};""")
  page.goto(url,wait_until='domcontentloaded',timeout=60000)
  page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
  page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(123);window.charStore.charFractionID(4);window.charStore.charOrganizationID(17);window.router.updateStatic('PlayerGameMenu')")
  page.get_by_role('button',name='Организация',exact=True).click()
  page.get_by_text('Family fixture',exact=True).wait_for()
  page.get_by_role('button',name='Фракция',exact=True).click()
  page.get_by_text('Faction fixture',exact=True).wait_for()
  assert page.get_by_text('Family fixture',exact=True).count()==0
  page.get_by_role('button',name='Организация',exact=True).click()
  page.get_by_text('Family fixture',exact=True).wait_for()
  assert page.get_by_text('Faction fixture',exact=True).count()==0
  assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.org.main.mainLoad').length===2")
  page.locator('#fractions .fractions__left').get_by_text('Парковка',exact=True).click()
  page.wait_for_function("window.__regalCalls.some(c=>c[0]==='client.org.main.vehiclesLoad')")
  page.evaluate("window.listernEvent('table.vehicles',true,JSON.stringify([{model:'sultan',number:'FIRST',rankName:'Member'},{model:'sultan',number:'SECOND',rankName:'Member'}]),false)")
  controls=page.get_by_text('Настроить доступы',exact=True);assert controls.count()==2
  controls.nth(0).click();controls.nth(1).click()
  page.wait_for_function("window.__heldRanks.length===2")
  page.evaluate('window.__heldRanks[1]();window.__heldRanks[0]()')
  page.get_by_text('1. Member',exact=True).wait_for()
  page.locator('.popup__newhud_button').get_by_text('Выбрать',exact=True).click()
  assert page.evaluate("window.__regalCalls.filter(c=>c[0]==='client.org.main.updateVehicleRank').length===1 && window.__regalCalls.some(c=>c[0]==='client.org.main.updateVehicleRank'&&c[1]==='SECOND'&&c[2]===1)")
  assert not errors,errors
  page.close()
 print('PASS actual F2 family/faction navigation and independent group routes at both widths')
 browser.close()
