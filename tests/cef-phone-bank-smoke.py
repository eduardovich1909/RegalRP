"""Actual packaged Fleeca UI: all data from game stores / scoped mocked bridge."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_PHONE_BANK_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height})
        errs=[];page.on('pageerror',lambda e:errs.append(str(e)))
        page.set_default_timeout(10000)
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);
        if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        const mock={'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]',
        'rpc.phone.getRecents':'[]','rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18}),
        'rpc.phone.getWeather':'[]','rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false})};
        if(Object.hasOwn(mock,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:mock[req.name]})),0);
        },invoke:()=>{}};""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000)
        page.wait_for_function("typeof window.router==='object'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charName('Artem Hayes');window.charStore.charBankMoney(125000);window.hudStore.isHudNewPhone(true)")
        root=page.locator('#newphone .newphone__image')
        root.get_by_role('button',name='Разблокировать телефон',exact=True).click()
        root.get_by_role('button',name='Банк',exact=True).click()
        bank=root.locator('#regal-fleeca-bank');bank.wait_for()
        assert '125' in bank.locator('.regal-bank-card strong').inner_text() and '000' in bank.locator('.regal-bank-card strong').inner_text()
        assert bank.get_by_text('Artem Hayes',exact=True).count()==1
        assert bank.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
        assert bank.locator('.regal-bank-card').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(28, 28, 30)'
        assert bank.get_by_role('button',name='Перевести',exact=False).is_disabled()
        page.evaluate('window.charStore.charSim(880000001)')
        bank.get_by_role('button',name='Перевести',exact=False).click()
        number=bank.get_by_role('textbox',name='Номер получателя')
        value=bank.get_by_role('textbox',name='Сумма перевода')
        number.fill('4386');value.fill('5000')
        assert bank.get_by_role('button',name='Продолжить',exact=True).is_disabled()
        number.fill('880000001')
        assert bank.get_by_role('button',name='Продолжить',exact=True).is_disabled()
        number.fill('880000002');value.fill('500a0')
        assert value.input_value()=='5000'
        if snapshot:root.screenshot(path=f'{snapshot}/form-{width}.png')
        bank.get_by_role('button',name='Продолжить',exact=True).focus();page.keyboard.press('Enter')
        def latest(event):return page.evaluate("(event)=>window.__regalCalls.filter(x=>x[0]===event).at(-1)",event)
        page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.phone.bank.quote')")
        request=latest('client.phone.bank.quote')
        assert request[2:]==[880000002,5000]
        def quote(req,token,number=880000002,amount=5000,code='ready'):
            page.evaluate("d=>window.listernEvent('phoneBankQuote',d)",dict(request=req,code=code,token=token,number=number,amount=amount,name='Daniel Brooks',balance=125000,fee=0))
        tok='a'*32
        quote('stale-request',tok)
        assert bank.get_by_text('Daniel Brooks',exact=True).count()==0
        quote(request[1],tok)
        bank.get_by_text('Daniel Brooks',exact=True).wait_for()
        assert bank.get_by_text('880000002',exact=True).count()==1
        if snapshot:root.screenshot(path=f'{snapshot}/confirm-{width}.png')
        bank.get_by_role('button',name='Отмена',exact=True).click()
        assert latest('client.phone.bank.confirm')[2:]==[tok,False]
        bank.get_by_role('button',name='Продолжить',exact=True).click()
        request2=latest('client.phone.bank.quote');assert request2[1]!=request[1]
        quote(request[1],tok);assert bank.get_by_text('Daniel Brooks',exact=True).count()==0
        tok2='b'*32;quote(request2[1],tok2)
        bank.get_by_text('Daniel Brooks',exact=True).wait_for()
        bank.get_by_role('button',name='Перевести',exact=True).click()
        confirm=latest('client.phone.bank.confirm');assert confirm[2:]==[tok2,True]
        assert bank.get_by_text('Перевод выполнен',exact=True).count()==0
        assert bank.get_by_role('button',name='Выполняется…',exact=True).is_disabled()
        page.evaluate("d=>window.listernEvent('phoneBankTransfer',d)",dict(request=confirm[1],token=tok,code='committed'))
        assert bank.get_by_text('Перевод выполнен',exact=True).count()==0
        page.evaluate("d=>window.listernEvent('phoneBankTransfer',d)",dict(request=confirm[1],token=tok2,code='unconfirmed'))
        bank.get_by_text('Результат не подтверждён. Проверьте баланс перед повторным переводом.',exact=True).wait_for()
        assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.phone.bank.confirm'&&x[3]===true).length")==1
        bank.get_by_role('button',name='Готово',exact=True).click()
        bank.get_by_role('button',name='Перевести',exact=False).click()
        bank.get_by_role('textbox',name='Номер получателя').fill('880000002');bank.get_by_role('textbox',name='Сумма перевода').fill('5000')
        bank.get_by_role('button',name='Продолжить',exact=True).click()
        request3=latest('client.phone.bank.quote');tok3='c'*32
        quote(request3[1],tok3)
        bank.get_by_role('button',name='Перевести',exact=True).click();confirm=latest('client.phone.bank.confirm')
        page.evaluate("d=>window.listernEvent('phoneBankTransfer',d)",dict(request=confirm[1],token=tok3,code='committed'))
        bank.get_by_text('Перевод выполнен',exact=True).wait_for()
        page.evaluate('window.charStore.charBankMoney(120000)')
        bank.get_by_role('button',name='Готово',exact=True).click()
        assert '120' in bank.locator('.regal-bank-card strong').inner_text()
        if snapshot:root.screenshot(path=f'{snapshot}/home-{width}.png')
        bank.get_by_role('button',name='Найти банкомат',exact=False).click()
        assert page.evaluate("window.__regalCalls.some(x=>x[0]==='gps.name'&&x[1]==='Ближайший банкомат')")
        assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.close')")
        assert not errs,errs
        print(f'PASS {width}x{height}: real packaged Fleeca UI and exact request/token mock, no optimistic outcome, cancel, stale, failure, commit and ATM route')
        page.close()
    browser.close()
