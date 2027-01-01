"""Actual production HUD path using mocked native telemetry and no GTA."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8896/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    page.route("**/*",lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script("""window.name='regal-preview';window.mp={events:{add:()=>{},remove:()=>{}},trigger:()=>{},invoke:()=>{}};
    window.__telemetry={active:true,epoch:1,speed:94,maxSpeed:240,fuel:{liters:80,capacity:200,percent:40,applicable:true},gear:3,engine:true,locked:true,rightIL:true,leftIL:false,lowBeam:true,highBeam:false,belt:true,beltSupported:true,cruise:false,tripKm:1.2345,doorState:'closed'};""")
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true)")
    page.wait_for_function("typeof window.vehicleState==='object'")
    page.evaluate("window.vehicleState.telemetry(window.__telemetry);window.hudStore.inVehicle(true)")
    root=page.locator("#regal-vehicle-hud");root.wait_for(timeout=10000)
    assert root.locator(".digital-reading .regal-speed-arc").count()==1,"new arc cluster required"
    assert root.locator("[data-hud-state='doors']").count()==1,"actual door state has its own icon"
    assert root.locator(".hudevo__speedometr_title").inner_text()=="94"
    assert root.get_by_text("80 / 200 л",exact=True).count()==1
    assert root.get_by_text("3",exact=True).count()==1
    assert root.locator(".trip").inner_text().replace("\n"," ")=="1.23 км"
    assert root.locator(".filled").evaluate("e=>e.style.width")=="40%"
    assert root.locator("[data-hud-state='locked']").get_attribute("data-active")=="true"
    assert root.locator("[data-hud-state='belt']").get_attribute("data-active")=="true"
    assert root.locator("[data-hud-state=engine]").evaluate("e=>getComputedStyle(e).color")=="rgb(255, 255, 255)"
    assert root.locator("[data-hud-state=cruise]").evaluate("e=>getComputedStyle(e).color")=="rgb(237, 37, 40)"
    page.evaluate("window.vehicleState.telemetry({...window.__telemetry,rpm:1,highBeam:true})")
    assert root.evaluate("e=>e.classList.contains('rev-limit')")
    assert root.locator("[data-hud-state=lights]").evaluate("e=>getComputedStyle(e).color")=="rgb(51, 140, 255)"
    page.evaluate("window.vehicleState.telemetry(window.__telemetry)")
    assert not root.evaluate("e=>e.classList.contains('rev-limit')")
    status_top=root.locator(".status-row > span").evaluate_all("xs=>xs.map(e=>e.getBoundingClientRect().top)")
    assert max(status_top)-min(status_top)<2,"status icons must remain aligned"
    if os.environ.get("REGAL_CAR_HUD_SNAPSHOT"):
        # A neutral demo backdrop makes the transparent in-game HUD legible;
        # this is only the screenshot fixture, never a production style.
        page.evaluate("document.documentElement.style.backgroundColor='#202226';document.body.style.backgroundColor='#202226'")
        root.screenshot(path=os.environ["REGAL_CAR_HUD_SNAPSHOT"])
    page.evaluate("window.vehicleState.speed(199);window.vehicleState.doors(false);window.vehicleState.fuel(200,2)")
    assert root.locator(".hudevo__speedometr_title").inner_text()=="94"
    assert root.get_by_text("80 / 200 л",exact=True).count()==1
    page.evaluate("window.vehicleState.telemetry({active:false,epoch:2,tripKm:0});window.hudStore.inVehicle(false)")
    root.wait_for(state="detached")
    page.evaluate("window.vehicleState.telemetry({...window.__telemetry,epoch:3,speed:0,fuel:{liters:null,capacity:120,percent:null,applicable:true},gear:null,engine:false,locked:false,lowBeam:false,highBeam:false,belt:false,tripKm:0});window.hudStore.inVehicle(true)")
    root.wait_for();assert root.locator(".hudevo__speedometr_title").inner_text()=="0"
    assert root.locator(".trip").inner_text().replace("\n"," ")=="0.00 км"
    assert root.get_by_text("80 / 200 л",exact=True).count()==0
    assert root.locator("[data-hud-state='locked']").get_attribute("data-active")=="false"
    page.evaluate("window.vehicleState.telemetry(window.__telemetry)")
    assert root.locator(".hudevo__speedometr_title").inner_text()=="0","stale epoch ignored"
    page.evaluate("window.vehicleState.isToggledVehicleHud(false)");root.wait_for(state="detached")
    page.evaluate("window.vehicleState.isToggledVehicleHud(true)");root.wait_for()
    print("PASS actual CEF vehicle HUD: speed/fuel capacity/bar, actual gear/lock/belt/trip, stale callback/reset and setting toggle")
    assert not errors,errors
    browser.close()
