"""Actual packaged bar UI, server catalogue fixture, no real purchase or live GTA."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8906/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_CLUB_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(10000)
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__calls=[];
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{window.__calls.push(args);},invoke:()=>{}};
        window.__bar=(owner=false,leader=false)=>({club:12,venue:'Tequi-la-la',owner,canSetPrice:leader,materials:owner?25:null,products:[{itemId:23,name:'Asahi',price:75,stock:owner?4:null},{itemId:24,name:'Midori',price:115,stock:owner?9:null},{itemId:25,name:'Yamazaki',price:150,stock:owner?2:null}]});""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'&&typeof window.regalClubMenu==='object'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.regalClubMenu.setOpen(true,1,window.__bar())")
        menu=page.locator('#regal-club-menu');menu.wait_for()
        box=menu.bounding_box();assert 420<=box['width']<=618 and box['x']>10 and box['x']+box['width']<width*.6 and box['height']<height/2
        assert menu.evaluate("e=>getComputedStyle(e).fontFamily.includes('Regal Inter')")
        assert menu.evaluate("e=>getComputedStyle(e).backgroundColor")=='rgba(9, 10, 12, 0.94)'
        assert menu.locator('.regal-compact-header h2').inner_text()=='Tequi-la-la'
        assert menu.locator('.regal-compact-header span').inner_text()=='Алкоголь'
        cards=menu.locator('.club-drink-card');assert cards.count()==3
        assert [cards.nth(i).get_attribute('data-tone') for i in range(3)]==['amber','emerald','copper']
        atmospheres=cards.locator('.club-art').evaluate_all("els=>els.map(e=>getComputedStyle(e).backgroundImage)")
        assert len(set(atmospheres))==3 and all('radial-gradient' in value for value in atmospheres),atmospheres
        assert cards.locator('.club-product strong').all_inner_texts()==['Asahi','Midori','Yamazaki']
        assert cards.locator('.club-product-type').all_inner_texts()==['Пиво','Ликёр','Виски']
        assert cards.locator('.club-product span').all_inner_texts()==['$ 75','$ 115','$ 150']
        assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Asahi'
        assert menu.locator('.club-buy').inner_text()=='Купить'
        assert menu.locator('kbd,.club-hint').count()==0 and 'Esc' not in menu.inner_text() and 'Enter' not in menu.inner_text()
        assert menu.get_by_role('button',name='Закрыть',exact=True).get_attribute('title')=='Закрыть'
        imgs=cards.locator('img');page.wait_for_function("Array.from(document.querySelectorAll('#regal-club-menu .club-drink-card img')).length===3&&Array.from(document.querySelectorAll('#regal-club-menu .club-drink-card img')).every(i=>i.complete&&i.naturalWidth===512)")
        assert [imgs.nth(i).get_attribute('src') for i in range(3)]==['cloud/inventoryItems/items/23.png','cloud/inventoryItems/items/24.png','cloud/inventoryItems/items/25.png']
        assert menu.get_by_text('Склад',exact=True).count()==0 and menu.get_by_text('Установить цену',exact=True).count()==0
        cards.nth(2).click();assert cards.nth(2).get_attribute('aria-pressed')=='true' and menu.locator('.club-buy').get_attribute('aria-label')=='Купить Yamazaki, $ 150'
        cards.first.click();assert page.evaluate("window.__calls.filter(x=>x[0]==='client.club.action').length")==0
        if snapshot:
            menu.screenshot(path=f'{snapshot}/club-customer-{width}.png')
            page.screenshot(path=f'{snapshot}/club-customer-full-{width}.png',omit_background=True)
        page.keyboard.down('ArrowRight');assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Asahi';page.keyboard.up('ArrowRight')
        assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Midori' and menu.locator('.club-drink-card.selected .club-product span').inner_text()=='$ 115'
        # Simulate the two copies of one simultaneous physical release in one
        # browser turn, independent of Playwright scheduling/host CPU load.
        page.evaluate("window.dispatchEvent(new KeyboardEvent('keyup',{key:'ArrowRight'}));window.listernEvent('clubMenuKey',1,'ArrowRight')")
        assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Yamazaki'
        # Separate rapid browser releases must not be deduplicated.
        page.keyboard.press('ArrowLeft');assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Midori'
        page.keyboard.press('ArrowRight');assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Yamazaki'
        page.keyboard.press('ArrowLeft');assert menu.locator('.club-drink-card.selected .club-product strong').inner_text()=='Midori'
        page.keyboard.press('ArrowDown');assert 'focused' in menu.locator('.club-buy').get_attribute('class')
        page.keyboard.down('Enter');assert page.evaluate("window.__calls.filter(x=>x[0]==='client.club.action').length") == 0
        page.keyboard.up('Enter');page.wait_for_function("window.__calls.some(x=>x[0]==='client.club.action'&&x[1]===1&&x[2]===0&&x[3]===1)")
        # A second intentional release after the short purchase debounce is
        # accepted, while its same-turn native copy must not buy twice.
        page.wait_for_timeout(370)
        page.evaluate("window.dispatchEvent(new KeyboardEvent('keyup',{key:'Enter'}));window.listernEvent('clubMenuKey',1,'Enter')")
        assert page.evaluate("window.__calls.filter(x=>x[0]==='client.club.action').length") == 2
        # Server can update prices while the panel remains open; the selected drink remains.
        page.evaluate("let c=window.__bar();c.products[1].price=120;window.regalClubMenu.setCatalog(1,c)")
        assert menu.locator('.club-drink-card.selected .club-product span').inner_text()=='$ 120'
        page.evaluate("let c=window.__bar();c.products[1].price=999;window.regalClubMenu.setCatalog(2,c);window.regalClubMenu.setOpen(false,2)")
        assert menu.locator('.club-drink-card.selected .club-product span').inner_text()=='$ 120'
        page.keyboard.press('Escape');page.wait_for_function("window.__calls.some(x=>x[0]==='client.club.close'&&x[1]===1)")
        page.evaluate("window.regalClubMenu.setOpen(false,1)");menu.wait_for(state='detached')
        page.evaluate("window.regalClubMenu.setOpen(true,2,window.__bar(true,false))");menu.wait_for()
        menu.locator('.club-stock-toggle').click();assert menu.locator('.club-stock').get_by_text('Материалы',exact=True).count()==1 and menu.locator('.club-stock strong').all_inner_texts()==['25','4','9','2']
        assert menu.get_by_role('button',name='Установить цену').count()==0
        if snapshot:menu.screenshot(path=f'{snapshot}/club-manager-{width}.png')
        menu.get_by_role('button',name='Взять со склада').click();page.wait_for_function("window.__calls.some(x=>x[0]==='client.club.action'&&x[1]===2&&x[2]===1&&x[3]===0)")
        menu.get_by_role('button',name='Скрафтить').click();page.wait_for_function("window.__calls.some(x=>x[0]==='client.club.action'&&x[1]===2&&x[2]===2&&x[3]===0)")
        menu.get_by_role('button',name='Закрыть',exact=True).click();page.evaluate("window.regalClubMenu.setOpen(false,2)");menu.wait_for(state='detached')
        page.evaluate("window.regalClubMenu.setOpen(true,3,window.__bar(true,true))");menu.get_by_role('button',name='Установить цену').wait_for()
        if snapshot:menu.screenshot(path=f'{snapshot}/club-leader-{width}.png')
        menu.get_by_role('button',name='Установить цену').click();page.wait_for_function("window.__calls.some(x=>x[0]==='client.club.action'&&x[1]===3&&x[2]===3&&x[3]===0)")
        page.evaluate("window.regalClubMenu.setOpen(false,3)");menu.wait_for(state='detached')
        assert not page.evaluate("window.__calls.some(x=>x[0]==='client.club.close'&&x[1]===3)"), 'native price path owns close before input'
        # The other three club venues use their exact server item IDs too, not
        # a reused Tequi-la-la bottle or category placeholder. All assets decode.
        for token,club,venue,names,ids,types in [(4,10,'Bahama Mamas West',['Martini Asti','Sambuca','Campari'],[26,27,28],['Игристое вино','Ликёр','Горький ликёр']),(5,11,'Vanilla Unicorn',['На корке лимона','На бруснике','Русский стандарт'],[20,21,22],['Алкогольный напиток','Алкогольный напиток','Водка']),(6,13,'Diamond Penthouse',['Дживан','Арарат','Noyan Tapan'],[29,30,31],['Коньяк','Коньяк','Винный напиток'])]:
            catalog={'club':club,'venue':venue,'owner':False,'canSetPrice':False,'materials':None,'products':[{'itemId':itemId,'name':name,'price':cost,'stock':None} for itemId,name,cost in zip(ids,names,[75,115,150])]}
            page.evaluate('(args)=>window.regalClubMenu.setOpen(true,args[0],args[1])',[token,catalog]);menu.wait_for()
            page.wait_for_function("Array.from(document.querySelectorAll('#regal-club-menu .club-drink-card img')).length===3&&Array.from(document.querySelectorAll('#regal-club-menu .club-drink-card img')).every(i=>i.complete&&i.naturalWidth===512)")
            assert menu.locator('.club-product strong').all_inner_texts()==names
            assert menu.locator('.club-product-type').all_inner_texts()==types
            assert [menu.locator('.club-drink-card img').nth(i).get_attribute('src') for i in range(3)]==[f'cloud/inventoryItems/items/{id}.png' for id in ids]
            if snapshot and width==1920:menu.screenshot(path=f'{snapshot}/club-venue-{club}-{width}.png')
            page.evaluate('(token)=>window.regalClubMenu.setOpen(false,token)',token);menu.wait_for(state='detached')
        assert not errors,errors
        print(f'PASS {width}x{height}: substantial real three-drink cards with exact packaged art, keyboard release/native dedup, exact selected drink/price, owner stock/craft/take, leader input action, stale sessions, no page errors')
        page.close()
    browser.close()
