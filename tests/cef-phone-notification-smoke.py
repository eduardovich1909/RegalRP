"""Actual REGAL HUD phone lock screen and chat, synthetic native/server data only."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];blocked=[]
    page.on('pageerror',lambda error:errors.append(str(error)))
    def route(request):
        if request.request.url.startswith(URL) or request.request.url.startswith('data:'):request.continue_()
        else:blocked.append(request.request.url);request.abort()
    page.route('**/*',route)
    raw="O'Brian\n<img src=x onerror=window.__attack=1> :blush:"
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__attack=0;
    window.__text="O'Brian\n<img src=x onerror=window.__attack=1> :blush:";
    window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
      window.__regalCalls.push(args);
      if(args[0]!=='__rpc:process')return;
      const req=JSON.parse(args[1]);if(!req.req)return;
      let result;
      if(req.name==='rpc.phone.isCall')result=false;
      if(req.name==='rpc.phone.settings.wallpaper')result='';
      if(req.name==='rpc.phone.getMessages')result=JSON.stringify([{Name:'Demo contact',Number:1234,Date:'2026-12-29T13:00:00',Type:0,Text:window.__text,Status:false}]);
      if(req.name==='rpc.phone.getContact')result=JSON.stringify({Name:'Demo contact',Number:1234});
      if(req.name==='rpc.phone.getDraftMessages')result='';
      if(req.name==='rpc.phone.getMessage')result=JSON.stringify([{Id:1,Text:window.__text,Date:'2026-12-29T13:00:00',Type:0,Me:false,Status:1}]);
      if(result!==undefined)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:result})),0);
    },invoke:()=>{}};""".replace('window.__text="O\'Brian\n','window.__text="O\'Brian\\n'))
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud()")
    page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.phone.notify.ready')")
    page.evaluate("window.serverStore.serverDateTime('2026-12-29T13:14:00+03:00')")
    def notify(number,name,text,avatar=None):
        page.evaluate("d=>window.listernEvent('phone.notify',JSON.stringify(d))",{'Number':number,'Name':name,'Text':text,'Avatar':avatar,'ReceivedAt':1700000000000})
        return page.locator('.regal-notification')
    n=notify(4386,'Forged bank label','Поступление на банковский счёт: $2 500')
    n.get_by_text('Банк',exact=True).wait_for()
    assert n.get_by_text('Forged bank label').count()==0
    assert n.locator('img').count()==1
    assert page.locator('.regal-lockscreen').count()==1
    assert page.locator('.lock-clock').get_by_text('13:14',exact=True).count()==1
    if os.environ.get('REGAL_PHONE_BANK_SNAPSHOT'):page.locator('#newphone .newphone__image').screenshot(path=os.environ['REGAL_PHONE_BANK_SNAPSHOT'])
    n=notify(99999997,'Forged auction label','Предмет продан. Средства зачислены.')
    n.get_by_text('Аукцион',exact=True).wait_for()
    if os.environ.get('REGAL_PHONE_AUCTION_SNAPSHOT'):page.locator('#newphone .newphone__image').screenshot(path=os.environ['REGAL_PHONE_AUCTION_SNAPSHOT'])
    n=notify(1234,'Demo contact',raw,'https://example.com/avatar.png')
    n.get_by_text('Demo contact',exact=True).wait_for()
    assert n.locator('.body').text_content()=="O'Brian\n<img src=x onerror=window.__attack=1> 😊"
    assert n.locator('.body img').count()==0 and page.evaluate('window.__attack')==0
    assert not any('example.com/avatar.png' in x for x in blocked)
    n=notify(999999999,'Long number','Обычное сообщение')
    n.get_by_text('999999999',exact=True).wait_for()
    n=notify(1234,'Demo contact',raw)
    n.get_by_text('Demo contact',exact=True).wait_for()
    page.evaluate("window.hudStore.isHudNewPhone(true,'mainmenu')")
    page.get_by_role('button',name='Разблокировать телефон',exact=True).click()
    page.get_by_role('button',name='Сообщения',exact=True).click()
    page.locator('.newphone__messages_element').first.click()
    msg=page.locator('.message').filter(has_text='O\'Brian').first
    msg.wait_for();assert '<img src=x' in msg.text_content()
    assert msg.locator('img').count()==0 and page.evaluate('window.__attack')==0
    page.evaluate("d=>window.listernEvent('msgAdd',d,'2026-12-29T13:14:00',0)",raw)
    page.wait_for_function("document.querySelectorAll('.message').length>=2")
    assert page.evaluate('window.__attack')==0
    page.evaluate("window.listernEvent('phone.notify','{bad json')")
    page.locator('.regal-notification').wait_for(state='detached')
    assert not errors,errors
    print('PASS actual bank/auction/contact lockscreen, local-only avatar, plain text, normal chat, msgAdd, malformed payload reset')
    browser.close()
