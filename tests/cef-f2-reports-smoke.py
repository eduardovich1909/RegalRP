import os
from playwright.sync_api import sync_playwright
from urllib.parse import urlparse
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8888/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height})
        errs=[];page.on('pageerror',lambda e:errs.append(str(e)))
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__calls=[];window.__staff=false;
        window.__report=(staff)=>({state:'ready',actor:77,staff,own:[],queue:staff?[{id:12,author:'Real Player',question:"Помогите <img src=x onerror=window.pwned=1>",opened:'2027-01-02T13:00:00',claimed:false,mine:false,owner:'',teleport:false,spectate:false}]:[]});
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__calls.push(args);if(args[0]==='client.regal.reports.load')setTimeout(()=>window.listernEvent('regal.reports.result',JSON.stringify(window.__report(window.__staff))),0);},invoke:()=>{}};""")
        page.goto(url,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.gameMenuView==='function'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.charStore.charName('Preview Player');window.router.updateStatic('PlayerGameMenu')")
        page.get_by_role('button',name='Репорты',exact=True).click()
        root=page.locator('.regal-reports');root.get_by_text('У вас нет обращений.').wait_for()
        assert root.get_by_role('button',name='Очередь репортов').count()==0
        root.get_by_role('textbox',name='Вопрос администрации').fill("Пожалуйста, помогите")
        root.get_by_role('button',name='Отправить',exact=True).click()
        assert page.evaluate("window.__calls.some(c=>c[0]==='client.regal.reports.create'&&c[1]==='Пожалуйста, помогите')")
        page.evaluate("window.__staff=true;window.listernEvent('regal.reports.result',JSON.stringify(window.__report(true)))")
        root.get_by_role('button',name='Очередь репортов').click();root.get_by_role('button',name='Взять',exact=True).count()
        root.get_by_text('Real Player',exact=False).first.click();assert root.get_by_text('<img src=x onerror=window.pwned=1>',exact=False).count()>=1;assert root.locator('img[src=x]').count()==0 and not page.evaluate('Boolean(window.pwned)');root.get_by_role('button',name='Взять',exact=True).click()
        assert page.evaluate("window.__calls.some(c=>c[0]==='client.regal.reports.action'&&c[1]===12&&c[2]==='claim')")
        page.evaluate("""let v=window.__report(true);Object.assign(v.queue[0],{claimed:true,mine:true,owner:'Preview Player',teleport:true,spectate:false});window.listernEvent('regal.reports.result',JSON.stringify(v))""")
        root.get_by_role('textbox',name='Ответ игроку').fill('Проверяю ситуацию')
        root.get_by_role('button',name='Ответить и закрыть').click()
        assert page.evaluate("window.__calls.some(c=>c[0]==='client.regal.reports.action'&&c[2]==='reply'&&c[3]==='Проверяю ситуацию')")
        assert root.get_by_role('button',name='Наблюдать').count()==0
        page.evaluate("window.listernEvent('regal.reports.result',JSON.stringify(window.__report(false)))")
        root.get_by_role('button',name='Очередь репортов').wait_for(state='detached')
        assert root.get_by_text('Real Player',exact=False).count()==0
        assert not errs,errs
        print(f'PASS {width}x{height}: F2 own create, verified staff capability and explicit own claim/reply, revoke')
        page.close()
    browser.close()
