"""Actual production CEF route, using synthetic server snapshot and mocked RAGE calls."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8895/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
      window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__regalCalls.push(args);},invoke:()=>{}};
      window.__parking={menu:'1234567890abcdef1234567890abcdef',scope:123,site:'Демонстрационные данные',free:2,total:4,safe:true,rows:[
        {id:1,model:'bati2',number:'BA123',status:'available',price:100,canDeliver:true},
        {id:2,model:'sanchez',number:'RA321',status:'occupied',price:null,canDeliver:false},
        {id:3,model:'t20',number:'T20DEMO',status:'stored',price:100,canDeliver:true},
        {id:4,model:'unknown_model',number:'Z900',status:'pending',price:null,canDeliver:false},
        {id:5,model:'sultan2',number:'ROUTE',status:'road',price:null,canDeliver:true,route:true}
      ]};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud()")
    page.wait_for_function("typeof window.hudEnter==='function'")
    page.evaluate("window.keysStore.updateName(9,69);window.hudEnter('PublicParkingService')")
    prompt=page.get_by_text("Автосервис парковки",exact=True)
    prompt.wait_for();assert prompt.count()==1
    assert prompt.locator("..").get_by_text("E",exact=True).count()==1
    if os.environ.get("REGAL_PARKING_PROMPT_SNAPSHOT"):
        prompt.locator("..").screenshot(path=os.environ["REGAL_PARKING_PROMPT_SNAPSHOT"])
    page.evaluate("window.hudEnter(-1)");prompt.wait_for(state="detached")
    def open_view():
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(window.__parking.scope);window.charStore.charMoney(1000);window.router.setView('PlayerPublicParking',window.__parking)")
        page.locator("#regal-public-parking").wait_for(timeout=10000)
    open_view()
    root=page.locator("#regal-public-parking");cards=root.locator(".parking-card")
    cards.first.wait_for();assert cards.count()==5
    assert root.locator(".parking-detail").count()==0,"detail must not exist before selection"
    assert root.locator(".parking-header h1").inner_text()=="Парковка"
    assert root.get_by_text("Демонстрационные данные",exact=True).count()==0
    assert root.locator(".parking-plate").first.evaluate("e=>getComputedStyle(e).backgroundColor")=="rgb(243, 243, 244)"
    assert "Manrope" in root.locator(".parking-status").first.evaluate("e=>getComputedStyle(e).fontFamily")
    assert root.locator(".parking-grid").evaluate("e=>getComputedStyle(e).gridTemplateColumns.split(' ').length") == 4
    assert cards.nth(1).get_by_text("Транспорт занят",exact=True).count()==1
    assert cards.nth(3).get_by_text("Нет изображения",exact=True).count()==1
    assert cards.nth(2).get_by_text("На хранении",exact=True).count()==1
    page.wait_for_function("Array.from(document.querySelectorAll('#regal-public-parking .parking-photo img')).length===4 && Array.from(document.querySelectorAll('#regal-public-parking .parking-photo img')).every(i=>i.complete&&i.naturalWidth>0)")
    root.get_by_role("button",name="Доступные",exact=True).click();assert cards.count()==3
    root.get_by_role("button",name="Все",exact=True).click();assert cards.count()==5
    search=root.get_by_role("searchbox",name="Поиск транспорта");search.fill("ra321");assert cards.count()==1;search.fill("")
    root.get_by_role("button",name="В избранное: BA123",exact=True).click()
    root.get_by_role("button",name="Избранное",exact=True).click();assert cards.count()==1
    root.get_by_role("button",name="Все",exact=True).click();assert cards.count()==5
    root.get_by_role("button",name="Транспорт RA321",exact=True).click()
    delivery=root.get_by_role("button",name="Доставить на парковку",exact=True);assert not delivery.is_enabled()
    root.get_by_role("button",name="Транспорт BA123",exact=True).click();assert delivery.is_enabled()
    assert root.get_by_text("$ 100",exact=True).count()==1
    assert root.get_by_text("2 / 4",exact=True).count()==1
    assert root.locator(".parking-grid").evaluate("e=>getComputedStyle(e).gridTemplateColumns.split(' ').length")==3
    page.keyboard.press("Escape");assert root.locator(".parking-detail").count()==0
    root.get_by_role("button",name="Транспорт BA123",exact=True).click()
    page.evaluate("window.charStore.charMoney(99);window.__regalCalls=[]");delivery.click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.publicParking.deliver')")==[]
    page.evaluate("window.charStore.charMoney(1000)")
    root.get_by_role("button",name="Транспорт T20DEMO",exact=True).click();assert delivery.is_enabled()
    assert root.get_by_text("На хранении",exact=True).count()>=1
    assert root.locator(".parking-detail-photo img").get_attribute("src")=="cloud/inventoryItems/vehicle/t20.png"
    if os.environ.get("REGAL_PUBLIC_PARKING_SNAPSHOT"):
        root.locator(".parking-panel").screenshot(path=os.environ["REGAL_PUBLIC_PARKING_SNAPSHOT"])
    page.evaluate("window.__regalCalls=[]");delivery.click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.publicParking.deliver')")==[["client.publicParking.deliver","1234567890abcdef1234567890abcdef",3]]
    assert not root.get_by_role("button",name="Запрос обрабатывается…",exact=True).is_enabled()
    page.evaluate("window.router.setHud()");root.wait_for(state="detached")
    open_view();root.get_by_role("button",name="Транспорт ROUTE",exact=True).click()
    assert root.get_by_text("Стоимость доставки",exact=True).count()==0
    page.evaluate("window.charStore.charMoney(0);window.__regalCalls=[]")
    root.get_by_role("button",name="Построить маршрут",exact=True).click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.publicParking.deliver')")==[["client.publicParking.deliver","1234567890abcdef1234567890abcdef",5]]
    page.evaluate("window.router.setHud()");root.wait_for(state="detached")
    page.evaluate("window.__parking.scope=222;window.__parking.safe=false;window.__parking.free=0;window.__parking.rows.forEach(r=>r.canDeliver=false)")
    open_view();assert root.get_by_text("Зелёная зона",exact=True).count()==0
    root.get_by_role("button",name="Избранное",exact=True).click();assert cards.count()==0
    root.get_by_role("button",name="Все",exact=True).click()
    root.get_by_role("button",name="Транспорт BA123",exact=True).click();assert not root.get_by_role("button",name="Доставить на парковку",exact=True).is_enabled()
    root.get_by_role("button",name="Транспорт T20DEMO",exact=True).click()
    assert not root.get_by_role("button",name="Доставить на парковку",exact=True).is_enabled()
    assert root.get_by_text("Нет свободных мест",exact=True).count()>=1
    for w,h in [(1920,1080),(1280,720),(1024,576),(800,600)]:
        page.set_viewport_size({"width":w,"height":h})
        for panel in root.locator(".parking-grid,.parking-detail").all():
            b=panel.bounding_box();assert b and b["x"]>=0 and b["x"]+b["width"]<=w+1 and b["y"]>=0 and b["y"]+b["height"]<=h+1,b
    print("PASS parking: compact white plates, hidden/selected detail, exact photos, search, favorite scope, payment guard, route, no free space and responsive layout")
    assert not errors,errors
    browser.close()
