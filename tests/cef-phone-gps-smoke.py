"""Actual standalone F3 GPS route, with synthetic native/server catalogue data."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8897/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__routeCalls=[];
     window.__gps={state:'ready',revision:12,position:{x:-280.0288,y:-889.7692,z:31.08},
       categories:[{id:0,name:'Важное',icon:'recent'},{id:1,name:'Аренда транспорта',icon:'recent'},{id:2,name:'Автосервис парковки',icon:'recent'}],
       rows:[
        {key:'0:0:0',category:0,categoryName:'Важное',name:'Автошкола',pos:{x:435.8382,y:-984.11847,z:0},dist:722},
        {key:'1:0:0',category:1,categoryName:'Аренда транспорта',name:'Городская аренда транспорта #2',pos:{x:-280.0288,y:-889.7692,z:0},dist:0,description:'Пункт аренды транспорта'},
        {key:'2:0:0',category:2,categoryName:'Автосервис парковки',name:'Демо парковка',pos:{x:-260,y:-870,z:0},dist:28,description:'Демонстрационное место — не активный сервис'}]};
     window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);
        if(args[0]==='client.phone.gps.refresh')setTimeout(()=>window.listernEvent('phoneGpsLoad'),5);
        if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        let result;
        if(req.name==='rpc.phone.isCall')result=false;
        if(req.name==='rpc.phone.gps.catalog')result=JSON.stringify(window.__gps);
        if(req.name==='rpc.getStreetName'){result='Демо-улица';}
        if(req.name==='rpc.getAreaName')result='Демонстрационный район';
        if(req.name==='rpc.navigation.setRoute'){window.__routeCalls.push(req);result=JSON.stringify({ok:req.args.session===1&&req.args.revision===window.__gps.revision&&window.__gps.rows.some(row=>row.key===req.args.key)});}
        if(result!==undefined)setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:result})),0);
     },invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    def open_nav(session):
        page.evaluate(f"window.FadeScreen(false,0);window.router.setHud();window.regalNavigation.setOpen(true,{session},window.__gps)")
        page.locator("#regal-navigation").wait_for(timeout=10000)
    def close_nav(session):
        page.evaluate(f"window.regalNavigation.setOpen(false,{session})")
        page.locator("#regal-navigation").wait_for(state="detached",timeout=10000)
    open_nav(1)
    root=page.locator("#regal-navigation");rows=root.locator(".nav-row")
    rows.first.wait_for();assert rows.count()==3
    assert root.get_by_text("Загрузка…",exact=True).count()==0
    assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='client.phone.gps.refresh')")
    # More real catalogue rows remain reachable in one column, with no visible scrollbar.
    assert root.locator('.nav-list').evaluate("e=>getComputedStyle(e).scrollbarWidth")=='none'
    assert root.locator('.nav-list').evaluate("e=>getComputedStyle(e).flexDirection")=='column'
    assert page.locator("#newphone").count()==0
    assert root.locator(".gps-map-image").count()==0
    box=root.bounding_box();assert 390<=box["width"]<=391 and box["height"]<=368 and box["x"]<100 and box["y"]+box["height"]<900
    if os.environ.get("REGAL_PHONE_GPS_LIST_SNAPSHOT"):
        page.screenshot(path=os.environ["REGAL_PHONE_GPS_LIST_SNAPSHOT"])
    cat=root.get_by_role("button",name="Аренда транспорта",exact=True);cat.focus()
    page.keyboard.down("Space");assert rows.count()==3
    page.keyboard.up("Space");assert rows.count()==1
    assert root.locator(".gps-map-image").count()==0
    root.get_by_role("button",name="Назад",exact=True).click();assert rows.count()==3
    search=root.get_by_role("searchbox",name="Поиск места")
    search.fill("парков");assert rows.count()==1
    row=root.get_by_role("button",name="Место Демо парковка",exact=True);row.focus()
    page.keyboard.down("Enter");assert root.get_by_role("button",name="Построить маршрут",exact=True).count()==0
    assert page.evaluate("window.__routeCalls.length")==0
    page.keyboard.up("Enter")
    root.get_by_role("button",name="Построить маршрут",exact=True).wait_for()
    assert root.get_by_text("28 м по прямой",exact=True).count()==1
    assert root.locator(".gps-map-image").count()==1
    page.wait_for_function(r"""new Promise(resolve=>{const el=document.querySelector('#regal-navigation .gps-map-image');if(!el)return resolve(false);const match=el.style.backgroundImage.match(/url\(["']?(.*?)["']?\)/);if(!match)return resolve(false);const im=new Image();im.onload=()=>resolve(im.naturalWidth===8192);im.onerror=()=>resolve(false);im.src=match[1];})""")
    if os.environ.get("REGAL_PHONE_GPS_SNAPSHOT"):
        page.screenshot(path=os.environ["REGAL_PHONE_GPS_SNAPSHOT"])
    route=root.get_by_role("button",name="Построить маршрут",exact=True);route.focus()
    page.keyboard.down("Space");assert page.evaluate("window.__routeCalls.length")==0
    page.keyboard.up("Space")
    page.wait_for_function("window.__routeCalls.length===1")
    page.wait_for_timeout(150);assert page.evaluate("window.__routeCalls.length")==1
    req=page.evaluate("window.__routeCalls[0]")
    assert '"revision": 12' in __import__("json").dumps(req,ensure_ascii=False)
    assert '"session": 1' in __import__("json").dumps(req,ensure_ascii=False)
    assert '2:0:0' in __import__("json").dumps(req,ensure_ascii=False)
    page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.navigation.close'&&x[1]===1)")
    close_nav(1)
    page.evaluate("window.__gps={state:'error',revision:13,position:null,categories:[],rows:[]}")
    open_nav(2);root.get_by_text("Не удалось загрузить навигатор",exact=True).wait_for()
    assert root.locator(".gps-map-image").count()==0
    assert rows.count()==0;assert page.evaluate("window.__routeCalls.length")==1
    close_nav(2)
    page.evaluate("window.__gps={state:'ready',revision:14,position:null,categories:Array.from({length:12},(_,i)=>({id:i,name:'Категория '+i,icon:'recent'})),rows:[]}")
    open_nav(3);assert rows.count()==12
    listbox=root.locator('.nav-list');listbox.hover()
    page.mouse.wheel(0,800);page.wait_for_timeout(250)
    assert listbox.evaluate("e=>e.scrollTop")>0
    rows.last.focus();assert rows.last.evaluate("e=>{const r=e.getBoundingClientRect(), l=e.parentElement.getBoundingClientRect();return r.bottom<=l.bottom+1}")
    close_nav(3)
    page.evaluate("window.hudStore.isHudNewPhone(true)")
    phone=page.locator("#newphone");phone.wait_for()
    phone.get_by_role("button",name="Разблокировать телефон",exact=True).click()
    assert phone.get_by_role("button",name="GPS",exact=True).count()==0
    print("PASS standalone F3: categories, search, map only on selection, guarded route, no phone GPS")
    assert not errors,errors
    browser.close()
