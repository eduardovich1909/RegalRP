"""Packaged inventory clothing input contract; synthetic catalog IDs, no live data."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8901/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
def item(idx,id,data,sql): return {"Index":idx,"ItemId":id,"Count":1,"Data":data,"SqlId":sql}
def action(page,name): return page.evaluate("(name)=>window.__regalCalls.filter(x=>x[0]===name)",name)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for gender in (True,False):
        page=browser.new_page(viewport={'width':1920,'height':1080})
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...a)=>window.__regalCalls.push(a),invoke:()=>{}};""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000)
        page.wait_for_function("typeof window.router==='object' && typeof window.getItem==='function' && typeof window.events?.callEvent==='function'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud()")
        page.wait_for_timeout(200)
        ids=[-11,-15,-10,-14,-4,-8,-6,-3,-12,-13,-2,-7]
        slots=[5,10,14,11,9,6,13,12,0,3,2,4]
        labels=['Верхняя одежда','Браслеты','Украшения','Часы','Брюки','Нижняя одежда','Обувь','Перчатки','Головной убор','Очки','Серьги','Аксессуары']
        # Actual purchased data is CatalogId_Texture_Gender (signed ItemId separately).
        # High synthetic IDs verify no client byte truncation or numeric sign coercion.
        data=[item(i,id,f'924_{i%4}_{gender}',100+i) for i,id in enumerate(ids)]
        data.append(item(len(ids),-11,f'925_1_{not gender}',300))
        page.evaluate("""([gender,items])=>{window.charStore.charGender(gender);window.events.callEvent('cef.inventory.InitData',JSON.stringify({inventory:items,accessories:[],fastSlots:[]}));window.router.updateStatic('PlayerInventory');}""",[gender,data])
        inv=page.locator('.regal-inventory');inv.wait_for()
        def drag(src,dst):
            page.evaluate('window.__regalCalls=[]')
            a=src.bounding_box();d=dst.bounding_box()
            page.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2);page.mouse.down()
            page.mouse.move(d['x']+d['width']/2,d['y']+d['height']/2,steps=8);page.mouse.up()
        def acknowledge(request,src,slot,next_item,old=None):
            page.evaluate("""([request,src,slot,item,old])=>{
            window.events.callEvent('cef.inventory.UpdateSlot','inventory',src,JSON.stringify(old?{...old,Index:src}:{Index:src,ItemId:0,Count:0,SqlId:0,Data:''}),false);
            window.events.callEvent('cef.inventory.UpdateSlot','accessories',slot,JSON.stringify({...item,Index:slot}),false);window.events.callEvent('cef.inventory.MoveDone',request);
            }""",[request,src,slot,next_item,old])
        equip=inv.locator('.regal-equip .box-item,.regal-equip-top .box-item,.regal-equip-bottom .box-item')
        page.evaluate('window.__regalCalls=[]')
        inv.locator('.regal-personal-grid .box-item').nth(0).click(button='right')
        page.get_by_role('button',name='надеть',exact=True).click()
        assert action(page,'client.gamemenu.inventory.use')==[['client.gamemenu.inventory.use','inventory',0]]
        for i,(slot,label) in enumerate(zip(slots,labels)):
            src=inv.locator('.regal-personal-grid .box-item').nth(i)
            dst=equip.locator(f'xpath=self::*[@title="{label}"]')
            drag(src,dst)
            calls=action(page,'client.gamemenu.inventory.move')
            assert len(calls)==1 and calls[0][:5]==['client.gamemenu.inventory.move','inventory',i,'accessories',slot],(i,label,calls,errors)
            assert inv.get_attribute('aria-busy')=='true'
            acknowledge(calls[0][5],i,slot,data[i])
            assert inv.get_attribute('aria-busy')=='false'
        # Context removal uses server-authoritative existing use path, no speculative swap.
        equipped=equip.nth(4)
        page.evaluate('window.__regalCalls=[]')
        equipped.click(button='right')
        page.get_by_role('button',name='снять',exact=True).click()
        assert action(page,'client.gamemenu.inventory.use')==[['client.gamemenu.inventory.use','accessories',5]]
        # Wrong-gender item must not produce a drag; server also enforces ownership/gender.
        drag(inv.locator('.regal-personal-grid .box-item').nth(len(ids)),equipped)
        assert action(page,'client.gamemenu.inventory.move')==[]
        assert not errors,errors
        page.close()
    browser.close()
print('PASS packaged clothing drag: all signed clothing IDs, both genders, explicit use/removal, no stale optimistic moves')
