"""Rental CEF smoke: actual Svelte route with mocked client bridge."""
import os
import json
import re
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
items=[
    {"Id":101,"Model":"Faggio","Price":150,"IsJob":False},
    {"Id":102,"Model":"Sanchez","Price":350,"IsJob":False},
    {"Id":103,"Model":"Hexer","Price":400,"IsJob":False},
    {"Id":104,"Model":"bati2","Price":500,"IsJob":False},
    {"Id":105,"Model":"daemon2","Price":500,"IsJob":True},
    {"Id":106,"Model":"bagger","Price":666,"IsJob":False},
]
def with_quotes(rows,vip=0,level=1):
    discount=[1,.9,.85,.8,.75,.75][vip]
    scale=1 if level<=2 else 1.5 if level<=4 else 2 if level<=6 else 4.5 if level<=9 else 6 if level<=19 else 8
    return [dict(row,Prices=[round(round(row["Price"]*h*discount)*scale) for h in range(1,2 if row["IsJob"] else 9)]) for row in rows]
items=with_quotes(items)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH","/usr/bin/chromium"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>window.__regalCalls.push(args),invoke:()=>{}};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("""items=>{window.FadeScreen(false,0);window.charStore.charMoney(100000);window.charStore.charLVL(1);window.accountStore.accountVip(0);window.__regalCalls=[];window.router.setView('PlayerRentCar',items);}""",items)
    root=page.locator("#arenda-page");root.wait_for()
    assert root.locator(".arendaicon-off").count()==0,"old decorative power icon remains"
    cards=root.locator(".rent-card");assert cards.count()==6
    names=["Faggio Sport","Sanchez (livery)","Hexer","Bati 801RR","Daemon Custom","Bagger"]
    for i,name in enumerate(names):
        assert cards.nth(i).get_by_text(name,exact=True).count()==1
    page.wait_for_function("Array.from(document.querySelectorAll('.rent-card .rent-photo')).length===6&&Array.from(document.querySelectorAll('.rent-card .rent-photo')).every(i=>i.complete&&i.naturalWidth>0)")
    page.wait_for_function("Array.from(document.querySelectorAll('.rent-card .rent-brand-logo')).length===6&&Array.from(document.querySelectorAll('.rent-card .rent-brand-logo')).every(i=>i.complete&&i.naturalWidth>0)")
    assert len(set(cards.locator(".rent-photo").evaluate_all("items=>items.map(i=>i.src)")))==6
    print("PASS six exact model photos, manufacturers and no power icon")
    open1=cards.nth(0).get_by_role("button",name="Арендовать",exact=True)
    open1.focus();page.keyboard.press("Enter")
    detail=root.locator(".rent-detail");detail.wait_for()
    slider=detail.get_by_role("slider",name="Срок аренды")
    slider.focus();page.keyboard.press("End")
    assert slider.input_value()=="8"
    detail.get_by_role("button",name="Цвет 3",exact=True).click()
    page.keyboard.press("Escape");detail.wait_for(state="detached")
    assert open1.evaluate("e=>document.activeElement===e"),"focus not restored"
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.exit').length")==0
    job=cards.nth(4).get_by_role("button",name="Арендовать",exact=True)
    job.click();detail.wait_for();assert detail.get_by_role("slider").count()==0
    detail.get_by_role("button",name="Арендовать сейчас").click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.buy')")==[["client.rentcar.buy",105,0,1,500]],"stale hours/color on job rental"
    print("PASS Escape back, focus restored, exact server ID, job 1h reset")
    page.keyboard.press("Escape");detail.wait_for(state="detached")
    page.evaluate("window.charStore.charLVL(3);window.accountStore.accountVip(1);window.charStore.charMoney(100000);window.__regalCalls=[]")
    # Local store mutations do not rewrite an already issued server quote.
    open1.click();detail.wait_for()
    assert "150" in detail.locator(".rent-total").inner_text()
    page.keyboard.press("Escape");detail.wait_for(state="detached")
    page.evaluate("rows=>window.router.setView('PlayerRentCar',JSON.stringify(rows))",with_quotes(items,1,3))
    open1=cards.nth(0).get_by_role("button",name="Арендовать",exact=True)
    open1.click();detail.wait_for()
    assert "202" in detail.locator(".rent-total").inner_text(),"server midpoint quote is 202, not JS half-up"
    slider=detail.get_by_role("slider",name="Срок аренды");slider.focus();page.keyboard.press("ArrowRight")
    assert slider.input_value()=="2"
    assert "405" in detail.locator(".rent-total").inner_text(),"server VIP/level quote must be exact"
    detail.get_by_role("button",name="Цвет 4",exact=True).click()
    page.evaluate("window.charStore.charMoney(0)")
    detail.get_by_role("button",name="Арендовать сейчас").click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.buy').length")==0,"insufficient funds bypass"
    page.evaluate("window.charStore.charMoney(100000)")
    detail.get_by_role("button",name="Арендовать сейчас").focus();page.keyboard.press("Enter")
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.buy')")==[["client.rentcar.buy",101,3,2,405]]
    page.keyboard.press("Escape");detail.wait_for(state="detached")
    page.keyboard.press("Escape")
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.exit')")==[["client.rentcar.exit"]]
    print("PASS exact rate/total, money check, native keyboard purchase and exit")
    page.evaluate("rows=>{window.__regalCalls=[];window.router.setView('PlayerRentCar',JSON.stringify(rows))}",with_quotes([{"Id":95,"Model":"mower","Price":0,"IsJob":True}]))
    root.locator(".rent-card").get_by_role("button",name="Арендовать",exact=True).click()
    detail.wait_for()
    assert "$0" in detail.locator(".rent-total").inner_text()
    detail.get_by_role("button",name="Арендовать сейчас").click()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.rentcar.buy')")==[["client.rentcar.buy",95,0,1,0]]
    page.keyboard.press("Escape");detail.wait_for(state="detached")
    # Unknown and malformed artwork should be explicit, not an unrelated vehicle.
    page.evaluate("""()=>{window.router.setView('PlayerRentCar',JSON.stringify([{Id:900,Model:'unlisted_model',Price:1,IsJob:false,Prices:[1,2,3,4,5,6,7,8]}]));}""")
    assert root.locator(".rent-card").count()==1
    assert root.get_by_text("Изображение отсутствует",exact=True).count()==1
    assert root.locator(".rent-photo").count()==0
    page.evaluate("window.router.setView('PlayerRentCar',JSON.stringify([{Id:900,Model:'unlisted_model',Price:1,IsJob:false,Prices:[0]}]))")
    assert root.get_by_text("Нет доступного транспорта",exact=True).count()==1
    page.evaluate("window.router.setView('PlayerRentCar','not-json')")
    assert root.get_by_text("Нет доступного транспорта",exact=True).count()==1
    page.evaluate("items=>window.router.setView('PlayerRentCar',JSON.stringify([...items,...items.map(x=>({...x,Id:x.Id+100}))]))",items)
    for w,h in [(1920,1080),(1280,1019),(1280,720),(1024,576),(800,600)]:
        page.set_viewport_size({"width":w,"height":h})
        panel=root.locator(".rent-panel");box=panel.bounding_box()
        assert box and box["x"]>=0 and box["y"]>=0 and box["x"]+box["width"]<=w+1 and box["y"]+box["height"]<=h+1,(w,h,box)
        assert panel.evaluate("e=>e.scrollWidth<=e.clientWidth+1")
        grid=root.locator(".rent-grid");grid.hover()
        if grid.evaluate("e=>e.scrollHeight>e.clientHeight"):
            page.mouse.wheel(0,1200);page.wait_for_timeout(120)
            assert grid.evaluate("e=>e.scrollTop>0")
        print(f"PASS rental responsive {w}×{h}")
    # The complete actual Svelte catalog must render each pinned exact model
    # URL and the correct GTA manufacturer, not just six demo fixtures.
    page.set_viewport_size({"width":1920,"height":1080})
    manifest=json.loads((Path(__file__).parent/"rental-vehicle-art-manifest.json").read_text())
    catalog=manifest["models"]
    all_items=[{"Id":1000+i,"Model":r["model"],"Price":1+i,"IsJob":False} for i,r in enumerate(catalog)]
    page.evaluate("items=>window.router.setView('PlayerRentCar',JSON.stringify(items))",with_quotes(all_items))
    page.wait_for_function("document.querySelectorAll('.rent-card').length===102")
    page.wait_for_function("""()=>{
      const photos=[...document.querySelectorAll('.rent-card .rent-photo')];
      const logos=[...document.querySelectorAll('.rent-card .rent-brand-logo')];
      return photos.length===100&&logos.length===78&&[...photos,...logos].every(i=>i.complete&&i.naturalWidth>0);
    }""",timeout=30000)
    results=page.locator(".rent-card").evaluate_all("""cards=>cards.map(c=>{
       const photo=c.querySelector('img.rent-photo'),logo=c.querySelector('img.rent-brand-logo');
       return {name:c.querySelector('h2').textContent,photo:photo?.getAttribute('src')??null,
       logo:logo?.getAttribute('src')??null,photoDimensions:photo?[photo.naturalWidth,photo.naturalHeight]:null,
       logoDimensions:logo?[logo.naturalWidth,logo.naturalHeight]:null};
    })""")
    assert len(results)==102
    for expected,actual in zip(catalog,results):
        key=expected["model"]; has_photo=expected["status"]=="available"; brand=expected["brandKey"]
        assert actual["name"]==expected["name"],(key,actual)
        assert actual["photo"]==(f"cloud/inventoryItems/vehicle/{key}.png" if has_photo else None),(key,actual)
        assert actual["logo"]==(f"cloud/vehicleBrands/{brand}.png" if brand else None),(key,actual)
        assert actual["photoDimensions"]==([expected["width"],expected["height"]] if has_photo else None),(key,actual)
        assert actual["logoDimensions"]==([384,384] if brand else None),(key,actual)
    assert root.locator(".rent-empty-photo").count()==2
    assert len({r["photo"] for r in results if r["photo"]})==100
    assert len({r["logo"] for r in results if r["logo"]})==32
    print("PASS all 102 live CEF rental cards: 100 exact decoded photo paths, 78 manufacturer instances over 32 unique emblems, only 2 honest custom photo gaps")
    # Verify the same civilian motorcycle catalog as the user's screenshot.
    source=(Path(__file__).parent.parent/"dotnet/resources/NeptuneEvo/Core/Rentcar.cs").read_text()
    civilian=[{"Id":int(i),"Model":m,"Price":int(v),"IsJob":False} for i,m,v in re.findall(r'new RentCarData\((\d+), "([^"]+)", (\d+), new List<RentCarId>\(\) \{ RentCarId.Civilian \}',source)]
    assert len(civilian)==12,civilian
    page.evaluate("items=>{window.charStore.charLVL(1);window.accountStore.accountVip(0);window.router.setView('PlayerRentCar',JSON.stringify(items));}",with_quotes(civilian))
    page.wait_for_function("""()=>document.querySelectorAll('.rent-card').length===12&&document.querySelectorAll('.rent-card .rent-photo').length===12&&[...document.querySelectorAll('.rent-photo,.rent-brand-logo')].every(img=>img.complete&&img.naturalWidth>0)""")
    assert root.locator(".rent-empty-photo").count()==0
    print("PASS all 12 civilian motorcycle cards have exact photos and matching logos")
    screenshot=os.environ.get("REGAL_RENTAL_ART_SCREENSHOT")
    if screenshot:
        root.locator(".rent-grid").evaluate("e=>e.scrollTop=e.scrollHeight")
        page.mouse.move(1,1)
        page.wait_for_timeout(120)
        page.screenshot(path=screenshot,animations="disabled")
    assert not errors,errors
    browser.close()
