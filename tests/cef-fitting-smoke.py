"""Actual compiled fitting interfaces on synthetic native data, without purchases in GTA."""
import os,json
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    def emit(name,*args):page.evaluate("([name,args])=>window.events.callEvent(name,...args)",[name,list(args)])
    def calls(name):return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
    def open_view(kind,price_list,price_type=0):
        data=dict(type=kind,gender=True,menuList=json.dumps(list(price_list)),priceType=price_type,priceList=json.dumps(price_list))
        page.evaluate("(d)=>{window.FadeScreen(false,0);window.router.setHud();window.__regalCalls=[];window.router.setView('BusinessClothes',d)}",data)
        root=page.locator('#regal-'+('clothing' if kind=='clothes' else kind))
        root.wait_for(timeout=10000)
        page.evaluate("()=>{window.charStore.charMoney(85000);window.accountStore.accountRedbucks(500)}")
        emit('cef.shop.purchaseReady',kind,True)
        return root
    def close_view(root):page.evaluate("window.router.setHud()");root.wait_for(state="detached",timeout=10000)
    def assert_layout(root,w,h):
        for panel in root.locator('.fit-header,.fit-categories,.fit-details,.fit-purchase').all():
            b=panel.bounding_box();assert b['x']>=0 and b['x']+b['width']<=w+1 and b['y']>=0 and b['y']+b['height']<=h+1,b
    top=[dict(Id=29,Variation=29,Name='Куртка',descName='Куртка[29]',Textures=[0,5,7],Price=450,Torso=14),dict(Id=31,Variation=31,Name='Рубашка',descName='Рубашка[31]',Textures=[2,4],Price=720,Torso=14)]
    root=open_view('clothes',{'Tops':[[29,450],[31,720]],'Shoes':[[21,500]]})
    assert root.locator('.fit-categories button').count()==2
    assert root.locator('.fit-buy').is_disabled()
    emit('cef.clothes.updateDictionary',top,'Tops')
    assert root.locator('.fit-options button').count()==2
    assert root.locator('.fit-purchase strong').inner_text()=='$ 450'
    root.locator('.fit-textures button').nth(1).click()
    assert ['client.clothes.setComponentVariation',11,29,5] in calls('client.clothes.setComponentVariation')
    assert calls('client.shop.getIndexToTextureName')[-1][-3:]==[5,29,'Tops']
    # stale name reply cannot label the currently previewed texture
    emit('cef.clothes.setName','Wrong',29,0,'Tops')
    emit('cef.clothes.setName','Wrong category',29,5,'Shoes')
    assert 'Wrong' not in root.inner_text()
    emit('cef.clothes.setName','Куртка синяя',29,5,'Tops')
    assert 'Куртка синяя' in root.inner_text()
    root.locator('.fit-options button').nth(1).click()
    assert root.locator('.fit-purchase strong').inner_text()=='$ 720'
    page.wait_for_timeout(1600)
    root.locator('.fit-buy').click()
    assert calls('client.clothes.buy')==[['client.clothes.buy','Tops',31,2]]
    assert root.locator('.fit-buy').is_disabled()
    emit('cef.shop.purchaseReady','clothes',True)
    root.locator('.fit-categories').get_by_role('button',name='Обувь').click()
    emit('cef.clothes.updateDictionary',top,'Tops') # stale menu response
    assert root.locator('.fit-options button').count()==0
    emit('cef.clothes.updateDictionary',[dict(Id=21,Variation=21,Name='Кроссовки',descName='Кроссовки',Textures=[3],Price=500)],'Shoes')
    assert root.locator('.fit-purchase strong').inner_text()=='$ 500'
    if os.environ.get('REGAL_FITTING_SNAPSHOT_DIR'):page.screenshot(path=os.path.join(os.environ['REGAL_FITTING_SNAPSHOT_DIR'],'clothes.png'))
    assert_layout(root,1920,1080)
    page.set_viewport_size({"width":1280,"height":720});assert_layout(root,1280,720)
    root.locator('.fit-exit').click();assert calls('client.shop.close')==[['client.shop.close']]
    close_view(root)
    root=open_view('clothes',{'Tops':[[29,250]]},1)
    emit('cef.clothes.updateDictionary',[dict(Id=29,Variation=29,Name='Куртка',descName='Куртка',Textures=[0],Donate=250)],'Tops')
    assert root.locator('.fit-header strong').inner_text()=='500 RC'
    assert root.locator('.fit-purchase strong').inner_text()=='250 RC'
    close_view(root)
    page.set_viewport_size({'width':1920,'height':1080})
    root=open_view('barber',{'Hair':[[13,4500]],'Beard':[[2,600]]})
    emit('cef.clothes.updateDictionary',[dict(Id=13,Variation=13,Name='Длинная чёлка',descName='Длинная чёлка',Price=4500)],'Hair')
    palette=[dict(gtaid=0,r=20,g=20,b=20,a=1),dict(gtaid=1,r=42,g=32,b=24,a=1)]
    emit('cef.clothes.getColor',palette,'Hair')
    root.get_by_role('button',name='Дополнительный цвет 1',exact=True).click()
    assert calls('client.clothes.setHairColor')[-1]==['client.clothes.setHairColor',0,1]
    if os.environ.get('REGAL_FITTING_SNAPSHOT_DIR'):page.screenshot(path=os.path.join(os.environ['REGAL_FITTING_SNAPSHOT_DIR'],'barber.png'))
    assert_layout(root,1920,1080)
    page.set_viewport_size({'width':1280,'height':720})
    root.locator('.fit-categories').get_by_role('button',name='Борода').click()
    emit('cef.clothes.updateDictionary',[dict(Id=2,Variation=2,Name='Якорь',descName='Якорь',Price=600)],'Beard')
    emit('cef.clothes.getColor',palette,'Beard')
    assert root.locator('.fit-opacity input').input_value()=='1'
    root.locator('.fit-opacity input').evaluate("(e)=>{e.value='0.5';e.dispatchEvent(new Event('input',{bubbles:true}))}")
    assert calls('client.clothes.setHeadOverlay')[-1]==['client.clothes.setHeadOverlay',1,2,.5]
    page.wait_for_timeout(1600);root.locator('.fit-buy').click()
    assert calls('client.barber.buy')==[['client.barber.buy','Beard',2,0,0,.5]]
    assert_layout(root,1280,720)
    close_view(root)
    page.set_viewport_size({'width':1920,'height':1080})
    root=open_view('tattoo',{'Head':[[5,1500]],'Torso':[[1,7500]]})
    emit('cef.clothes.updateDictionary',[dict(Id=5,Name='Five Stars',descName='Five Stars',Dictionary='mpheist3_overlays',MaleHash='mpHeist3_Tat_000_M',FemaleHash='mpHeist3_Tat_000_F',Slots=[6],Price=1500)],'Head')
    assert calls('client.clothes.setDecoration')[-1][1]==1
    assert root.locator('.fit-purchase strong').inner_text()=='$ 1 500'
    if os.environ.get('REGAL_FITTING_SNAPSHOT_DIR'):page.screenshot(path=os.path.join(os.environ['REGAL_FITTING_SNAPSHOT_DIR'],'tattoo.png'))
    assert_layout(root,1920,1080)
    page.set_viewport_size({'width':1280,'height':720})
    page.wait_for_timeout(1600);root.locator('.fit-buy').click()
    assert calls('client.tattoo.buy')==[['client.tattoo.buy','Head',5]]
    assert_layout(root,1280,720)
    close_view(root)
    root=open_view('clothes',{'Tops':[]})
    assert root.locator('.fit-buy').is_disabled() and root.locator('.fit-options button').count()==0
    close_view(root);assert not errors,errors
    print('PASS actual clothing/barber/tattoo CEF: real currencies, exact texture/colors/opacity, stale responses, token-ready UI, 1920 and 1280, empty catalog')
    browser.close()
