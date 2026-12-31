"""Actual packaged REGAL inventory route, state and mouse/keyboard contracts.
Run against built CEF with mock native bridge, never against a live game DB."""
import base64
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
def slot(index,item_id,count=1,data="",remote_id=None):
    item={"Index":index,"ItemId":item_id,"Count":count,"SqlId":100+index,"Data":data}
    if remote_id is not None:item["remoteId"]=remote_id
    return item
items=[slot(0,5,3),slot(1,2),slot(2,1,2),slot(3,3,4),slot(4,4),
       slot(5,6),slot(6,7),slot(7,8),slot(8,9),slot(9,10),slot(12,11),slot(13,220,1,"sultan")]
accessories=[slot(0,-12,1,"2_0_true"),slot(3,-13,1,"2_0_true"),slot(5,-11,1,"1_0_true"),
             slot(8,-5,1,"40_0_true"),slot(9,-4,1,"1_0_true"),slot(13,-6,1,"1_0_true")]
backpack=[slot(0,1,1),slot(2,11,2),slot(5,5,2)]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
    window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...a)=>window.__regalCalls.push(a),invoke:()=>{}};""")
    page.goto(URL,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object' && typeof window.getItem==='function' && typeof window.events?.callEvent==='function'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud()")
    page.wait_for_timeout(200)
    page.evaluate("""([items,accessories,backpack])=>{
        window.events.callEvent('cef.inventory.InitData',JSON.stringify({inventory:items,accessories,fastSlots:[]}));
        window.events.callEvent('cef.inventory.InitMyData',20,JSON.stringify(backpack),true);
        window.charStore.survivalNeeds(74,42);
        window.events.callEvent('cef.inventory.Vitals',83,35);
        window.router.updateStatic('PlayerInventory');
    }""",[items,accessories,backpack])
    inv=page.locator('.regal-inventory')
    inv.wait_for()
    assert page.locator('.regal-character-shell').count()==0,'I must not include F2'
    assert page.locator('.box-nav').count()==0,'I must not include navigation tabs'
    assert inv.locator('.regal-personal .regal-inv-close').count()==1
    assert inv.locator('.regal-inv-header').count()==0
    assert inv.locator('.regal-storage-count').count()==0,'slot counts must not be presented as storage weight'
    assert inv.locator('.regal-character .regal-panel-head').count()==0,'no duplicate character heading'
    assert inv.locator('.regal-personal .regal-storage-weight').inner_text()=='— кг','no fabricated mass'
    assert inv.locator('.regal-other .regal-storage-weight').inner_text()=='— кг'
    assert inv.locator('.regal-backpack .regal-storage-weight').inner_text()=='— кг'
    assert inv.locator('.regal-personal-grid').evaluate('e=>parseFloat(getComputedStyle(e).gap)')>=4
    assert inv.locator('.regal-vitals').evaluate('e=>getComputedStyle(e).flexDirection')=='row'
    assert inv.evaluate('e=>parseFloat(getComputedStyle(e).backgroundColor.split(",").at(-1))>=.65'),'bright world must not obscure inventory'
    assert inv.locator('.regal-armor-slot .regal-equip-caption').inner_text()=='Бронежилет'
    assert inv.locator('.regal-bag-slot .regal-equip-caption').inner_text()=='Рюкзак'

    assert inv.locator('.regal-personal-grid .box-item').count()==100
    assert inv.locator('.regal-ground-grid .box-item').count()==30
    assert inv.locator('.regal-backpack-grid .box-item').count()==20
    # A late backpack packet must not show storage when the actual bag slot is empty.
    page.evaluate("window.events.callEvent('cef.inventory.UpdateSlot','accessories',8,JSON.stringify({Index:8,ItemId:0,Count:0,SqlId:0,Data:''}),false)")
    assert inv.locator('.regal-backpack').count()==0
    page.evaluate("bag=>window.events.callEvent('cef.inventory.UpdateSlot','accessories',8,JSON.stringify(bag),false)",accessories[3])
    assert inv.locator('.regal-backpack-grid .box-item').count()==20
    page.evaluate("bag=>window.events.callEvent('cef.inventory.InitMyData',20,JSON.stringify(bag),false)",backpack)
    assert inv.locator('.regal-backpack-grid .box-item').count()==20
    page.evaluate("bag=>window.events.callEvent('cef.inventory.InitMyData',20,JSON.stringify(bag),true)",backpack)
    assert inv.locator('.regal-equip .box-item,.regal-equip-top .box-item,.regal-equip-bottom .box-item').count()==15
    assert inv.locator('.regal-silhouette').count()==1
    assert inv.locator('.regal-quick .box-item').count()==3
    assert inv.locator('.regal-active-item').count()==1
    assert inv.locator('.regal-legacy-slots').count()==0
    held=dict(slot(1,228),SqlId=301)
    escaped=dict(slot(3,5),SqlId=303)
    page.evaluate("([held,legacy])=>window.events.callEvent('cef.inventory.InitData',JSON.stringify({fastSlots:[held,legacy]}),true)",[held,escaped])
    page.evaluate("window.events.callEvent('cef.inventory.ActiveItem',1,301)")
    assert inv.locator('.regal-active-item .item-png').count()==1
    assert inv.locator('.regal-quick .box-item').count()==3
    assert inv.locator('.regal-legacy-slots .box-item').count()==1
    page.evaluate("window.events.callEvent('cef.inventory.ActiveItem',1,999)")
    assert inv.locator('.regal-active-item .item-png').count()==0
    page.evaluate("window.events.callEvent('cef.inventory.InitData',JSON.stringify({fastSlots:[]}),true);window.events.callEvent('cef.inventory.ActiveItem',-1,0)")
    assert inv.locator('.regal-legacy-slots').count()==0
    assert inv.locator('.regal-personal-grid').evaluate('e=>e.scrollHeight>e.clientHeight'), inv.locator('.regal-personal-grid').evaluate('e=>({height:e.clientHeight,scroll:e.scrollHeight,rows:getComputedStyle(e).gridTemplateRows,box:e.closest(".regal-inv-columns").getBoundingClientRect().height})')

    assert '83%' in inv.locator('.regal-vital.health').inner_text()
    assert '74%' in inv.locator('.regal-vital.hunger').inner_text()
    assert '42%' in inv.locator('.regal-vital.thirst').inner_text()
    assert inv.locator('.regal-armor-label').count()==0
    assert inv.locator('.regal-armor-meter').get_attribute('aria-valuenow')=='35'
    assert inv.locator('.regal-armor-slot .box-item').count()==1
    assert inv.locator('.regal-bag-slot .box-item').count()==1
    assert inv.locator('.regal-vital.hunger svg').count()==1
    inv.locator('.regal-personal-grid .box-item').nth(99).scroll_into_view_if_needed()
    assert inv.locator('.regal-personal-grid').evaluate('e=>e.scrollTop>0')
    inv.locator('.regal-personal-grid').evaluate('e=>e.scrollTop=0')
    # approved actual local PNGs must load and the layout must have no overlaps.
    gas=inv.locator('.regal-personal-grid .box-item').nth(1).locator('.item-png')
    assert 'inventoryItems/items/2.png' in gas.evaluate('e=>e.style.backgroundImage')
    assert page.evaluate("""async()=>{const image=new Image();image.src=window.regalAssets.image('cloud/inventoryItems/items/2.png');await image.decode();return image.naturalWidth===512;}""")
    def check_layout(width,height):
        panels=[page.locator(x).bounding_box() for x in ['.regal-inv-left','.regal-character','.regal-personal']]
        for b in panels:
            assert b and b['x']>=-1 and b['y']>=-1 and b['x']+b['width']<=width+1 and b['y']+b['height']<=height+1,b
        assert panels[0]['x']+panels[0]['width']<=panels[1]['x']+1
        assert panels[1]['x']+panels[1]['width']<=panels[2]['x']+1
        assert inv.locator('.regal-personal-grid').evaluate('e=>getComputedStyle(e).gridTemplateColumns.split(" ").length')==5
    check_layout(1920,1080)
    if os.environ.get('REGAL_INVENTORY_SNAPSHOT'):
        # Actual packaged image is only the screenshot fixture, never a production background.
        bg=Path('src_cef/src/views/games/other/images/bg.png')
        if bg.exists():
            encoded=base64.b64encode(bg.read_bytes()).decode()
            page.evaluate("bg=>{document.documentElement.style.backgroundImage='url(data:image/png;base64,'+bg+')';document.documentElement.style.backgroundSize='cover';}",encoded)
        else:
            page.evaluate("document.documentElement.style.backgroundColor='#22262a'")
        page.mouse.move(0,0);page.wait_for_timeout(100)
        page.evaluate("held=>{window.events.callEvent('cef.inventory.InitData',JSON.stringify({fastSlots:[held]}),true);window.events.callEvent('cef.inventory.ActiveItem',1,301)}",held)
        page.screenshot(path=os.environ['REGAL_INVENTORY_SNAPSHOT'])
        if os.environ.get('REGAL_INVENTORY_NO_BAG_SNAPSHOT'):
            page.evaluate("window.events.callEvent('cef.inventory.UpdateSlot','accessories',8,JSON.stringify({Index:8,ItemId:0,Count:0,SqlId:0,Data:''}),false)")
            assert inv.locator('.regal-backpack').count()==0
            page.screenshot(path=os.environ['REGAL_INVENTORY_NO_BAG_SNAPSHOT'])
            page.evaluate("bag=>window.events.callEvent('cef.inventory.UpdateSlot','accessories',8,JSON.stringify(bag),false)",accessories[3])
        page.evaluate("window.events.callEvent('cef.inventory.InitData',JSON.stringify({fastSlots:[]}),true);window.events.callEvent('cef.inventory.ActiveItem',-1,0)")
    page.set_viewport_size({'width':1280,'height':1024});page.wait_for_timeout(100)
    check_layout(1280,1024)
    if os.environ.get('REGAL_INVENTORY_SNAPSHOT_1280'):
        page.screenshot(path=os.environ['REGAL_INVENTORY_SNAPSHOT_1280'])
    page.set_viewport_size({'width':1920,'height':1080});page.wait_for_timeout(100)
    # Native drag through actual rendered slots, not direct invocation.
    src=inv.locator('.regal-personal-grid .box-item').nth(0)
    dst=inv.locator('.regal-personal-grid .box-item').nth(14)
    page.evaluate('window.__regalCalls=[]')
    a=src.bounding_box();b=dst.bounding_box()
    page.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2)
    page.mouse.down()
    page.mouse.move(b['x']+b['width']/2,b['y']+b['height']/2,steps=12)
    page.mouse.up()
    calls=page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.move')")
    assert len(calls)==1 and calls[0][:5]==['client.gamemenu.inventory.move','inventory',0,'inventory',14],calls
    request=calls[0][5]
    assert isinstance(request,int) and request>0
    assert inv.get_attribute('aria-busy')=='true'
    assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='sounds.playInterface'&&x[1]==='inventory/drag_drop')")
    assert src.locator('.item-png').count()==1 and dst.locator('.item-png').count()==0,'no speculative item movement'
    page.evaluate("request=>window.events.callEvent('cef.inventory.MoveDone',request+1)",request)
    assert inv.get_attribute('aria-busy')=='true','stale acknowledgment ignored'
    # A second action while pending must not issue another slot-based request.
    page.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2);page.mouse.down()
    page.mouse.move(b['x']+b['width']/2,b['y']+b['height']/2,steps=6);page.mouse.up()
    assert page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.move').length")==1
    # Server sends one slot and the completion first, then the second slot.
    page.evaluate("request=>{window.events.callEvent('cef.inventory.UpdateSlot','inventory',0,JSON.stringify({ItemId:0,Count:0,SqlId:0,Data:''}),false);window.events.callEvent('cef.inventory.MoveDone',request)}",request)
    assert inv.get_attribute('aria-busy')=='true','ack alone cannot enable stale destination'
    page.evaluate("item=>window.events.callEvent('cef.inventory.UpdateSlot','inventory',14,JSON.stringify(item),false)",dict(items[0],Index=14))
    assert inv.get_attribute('aria-busy')=='false'
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='sounds.playInterface'&&x[1]==='inventory/drag_drop')")
    assert src.get_attribute("role") is None
    assert dst.get_attribute("role")=="button"
    page.evaluate("window.__regalCalls=[]")
    dst.focus();page.keyboard.press('Enter')
    context=page.locator('.box-use')
    context.wait_for()
    context.get_by_role('button',name='выбросить',exact=True).wait_for()
    page.keyboard.press('Escape');context.wait_for(state='detached')
    # Rejection returns the unchanged authoritative slots, never phantom copies.
    a=dst.bounding_box();b=src.bounding_box()
    page.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2);page.mouse.down()
    page.mouse.move(b['x']+b['width']/2,b['y']+b['height']/2,steps=6);page.mouse.up()
    request=page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.move').at(-1)[5]")
    page.evaluate("([request,item])=>{window.events.callEvent('cef.inventory.UpdateSlot','inventory',14,JSON.stringify(item),false);window.events.callEvent('cef.inventory.UpdateSlot','inventory',0,JSON.stringify({ItemId:0,Count:0,SqlId:0,Data:''}),false);window.events.callEvent('cef.inventory.MoveDone',request)}",[request,dict(items[0],Index=14)])
    assert inv.get_attribute('aria-busy')=='false' and dst.get_attribute('role')=='button' and src.get_attribute('role') is None
    assert not page.evaluate("window.__regalCalls.some(x=>x[0]==='sounds.playInterface'&&x[1]==='inventory/drag_drop')")
    # Lost completion: no local swap; timed-out move requires an exact fresh
    # personal and backpack snapshot, not an old acknowledgment.
    page.evaluate("window.__regalCalls=[]")
    a=dst.bounding_box();b=src.bounding_box()
    page.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2);page.mouse.down()
    page.mouse.move(b['x']+b['width']/2,b['y']+b['height']/2,steps=6);page.mouse.up()
    old_request=page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.gamemenu.inventory.move').at(-1)[5]")
    page.wait_for_function("window.__regalCalls.some(x=>x[0]==='client.inventory.resync')",timeout=7000)
    resync=page.evaluate("window.__regalCalls.find(x=>x[0]==='client.inventory.resync')[1]")
    assert resync!=old_request and inv.get_attribute('aria-busy')=='true'
    page.evaluate("request=>window.events.callEvent('cef.inventory.MoveDone',request)",old_request)
    assert inv.get_attribute('aria-busy')=='true'
    current_items=[dict(items[0],Index=14) if i==0 else item for i,item in enumerate(items)]
    current_items.sort(key=lambda i:i['Index'])
    page.evaluate("([request,items,accessories])=>{window.events.callEvent('cef.inventory.Close');window.events.callEvent('cef.inventory.InitData',JSON.stringify({inventory:items,accessories,fastSlots:[]}),true);window.events.callEvent('cef.inventory.MoveDone',request)}",[resync,current_items,accessories])
    assert inv.get_attribute('aria-busy')=='true','backpack snapshot still outstanding'
    page.evaluate("backpack=>window.events.callEvent('cef.inventory.InitMyData',20,JSON.stringify(backpack),true)",backpack)
    assert inv.get_attribute('aria-busy')=='false'
    # Trade data/nearby data still reach the single persistent inventory host.
    page.evaluate("window.events.callEvent('cef.inventory.InitTradeData','Trader','aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa')")
    inv.locator('.regal-trade').wait_for()
    assert inv.locator('.regal-trade .box-trade .box-item').count()==16
    page.evaluate("window.events.callEvent('cef.inventory.Close');window.router.updateStatic('PlayerGameMenu')")
    inv.wait_for(state='detached')
    page.locator('.regal-character-shell').wait_for()
    assert page.locator('.regal-personal-grid').count()==0,'F2 must not contain inventory'
    page.evaluate("window.router.updateStatic('PlayerInventory')")
    inv.wait_for()
    assert inv.locator('.regal-personal-grid .box-item').count()==100
    page.evaluate("window.__regalCalls=[]")
    inv.get_by_role('button',name='Закрыть инвентарь').click()
    assert page.evaluate("window.__regalCalls.some(x=>x[0]==='client.inventory.Close')")
    assert not errors,errors
    print('PASS actual packaged inventory: independent route, persistent data, real server capacities, assets, vitals, 1920×1080/1280×1024, confirmed drag, stale/denied/timeout resync, keyboard context, trade and close')
    browser.close()
