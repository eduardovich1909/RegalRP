"""Owner-approved gallery through packaged CEF, no live external image requests."""
import os,base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_GALLERY_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
PNG=base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRysAAAAASUVORK5CYII=')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height});page.set_default_timeout(10000)
        errors=[];blocked=[];images=[];page.on('pageerror',lambda e: errors.append(str(e)))
        def route(r):
            target=r.request.url
            if target.startswith('https://i.imgur.com/'):images.append(target);r.fulfill(status=200,content_type='image/png',body=PNG)
            elif target.startswith(URL) or target.startswith('data:'):r.continue_()
            else:blocked.append(target);r.abort()
        page.route('**/*',route)
        page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.__galleryAck=false;window.__galleryDeletes=[];
        window.__galleryRows=[['https://i.imgur.com/latest.png','2026-12-31T02:00:00+03:00'],['https://i.imgur.com/midnight.png','2026-12-30T21:05:00Z'],['https://i.imgur.com/earlier.png','2026-12-30T23:59:00+03:00'],['https://evil.example/track.jpg','?']];
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);if(args[0]==='client.phone.gallery.refresh'){window.regalPhoneGallery.replace(88,[['https://i.imgur.com/other.png','2027-01-01T00:00:00Z']]);return;}if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        const ret=res=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res}));
        if(req.name==='rpc.phone.deleteGallery'){
          window.__galleryDeletes.push(req.args);const accepted=window.__galleryAck;
          setTimeout(()=>{if(accepted){window.__galleryRows=window.__galleryRows.filter(row=>row[0]!==req.args.link);window.regalPhoneGallery.replace(77,window.__galleryRows);}ret(accepted);},450);return;
        }
        const values={'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]','rpc.phone.getGallery':JSON.stringify(window.__galleryRows),'rpc.phone.getContacts':JSON.stringify([{Name:'Т',List:[{Name:'Тест Контакт',Number:1234,IsSystem:false}]}]),'rpc.phone.getContact':JSON.stringify({Name:'Тест Контакт',Number:1234,IsSystem:false,IsAdded:true,IsBlackList:false}),'rpc.phone.getCurrentWeather':JSON.stringify({weatherId:1,hour:13,minute:0,temp:18}),'rpc.phone.settings.display':JSON.stringify({brightness:100,doNotDisturb:false})};
        if(Object.hasOwn(values,req.name))setTimeout(()=>ret(values[req.name]),0);
        },invoke:()=>{}};""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000);page.wait_for_function("typeof window.router==='object'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charUUID(77);window.regalPhoneGallery.replace(77,window.__galleryRows);window.hudStore.isHudNewPhone(true)")
        root=page.locator('#newphone .newphone__image');root.get_by_role('button',name='Разблокировать телефон',exact=True).click()
        home=root.locator('.regal-phone-home');home.wait_for();assert not images,'metadata prewarm must not download images';home.get_by_role('button',name='Галерея',exact=True).click()
        app=root.locator('.regal-photo-app');tiles=app.locator('.regal-photo-tile');tiles.first.wait_for()
        assert not app.get_by_text('Загрузка фото…').count();assert not page.evaluate("window.__regalCalls.some(c=>c[0]==='__rpc:process'&&JSON.parse(c[1]).name==='rpc.phone.getGallery')");assert tiles.count()==4 and app.locator('.regal-photo-grid').count()==3
        assert app.locator('.regal-photo-grid').first.locator('button').count()==2
        assert app.locator('.regal-photo-unavailable').count()==1
        assert app.evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(0, 0, 0)'
        assert not any('evil.example' in x for x in blocked),blocked
        if snapshot:root.screenshot(path=f'{snapshot}/gallery-{width}.png')
        tiles.first.click();viewer=app.locator('.regal-photo-view img');viewer.wait_for()
        assert viewer.evaluate('e=>getComputedStyle(e).objectFit')=='contain'
        assert viewer.get_attribute('src')=='https://i.imgur.com/latest.png'
        assert app.locator('.regal-photo-strip button').count()==4
        if snapshot:root.screenshot(path=f'{snapshot}/viewer-{width}.png')
        trash=app.get_by_role('button',name='Удалить фотографию');trash.click()
        sheet=app.get_by_role('dialog',name='Удаление фотографии');sheet.wait_for()
        assert sheet.locator('button').all_inner_texts()==['Удалить фото','Отмена']
        assert 'Удалить фото?' not in sheet.inner_text()
        if snapshot:root.screenshot(path=f'{snapshot}/delete-{width}.png')
        sheet.get_by_role('button',name='Отмена',exact=True).click();sheet.wait_for(state='detached');assert page.evaluate('window.__galleryDeletes.length')==0
        trash.click();sheet.get_by_role('button',name='Удалить фото',exact=True).click()
        page.wait_for_function('window.__galleryDeletes.length===1');assert viewer.get_attribute('src')=='https://i.imgur.com/latest.png'
        assert sheet.get_by_role('button',name='Удалить фото',exact=True).is_disabled()
        sheet.get_by_text('Не удалось удалить фото. Попробуйте ещё раз.').wait_for();assert viewer.count()==1
        page.evaluate('window.__galleryAck=true');sheet.get_by_role('button',name='Удалить фото',exact=True).click();sheet.wait_for(state='detached')
        page.wait_for_function("document.querySelectorAll('.regal-photo-tile').length===3")
        assert page.evaluate('window.__galleryDeletes.every(x=>x.link===\'https://i.imgur.com/latest.png\'&&x.actor===77)')
        root.get_by_role('button',name='Главный экран телефона',exact=True).click();home.wait_for()
        # Camera failure after actual native capture callback must dismiss loader.
        home.get_by_role('button',name='Камера',exact=True).click();page.locator('#photo.regal-camera').wait_for()
        page.evaluate("window.events.callEvent('camera.close',true);window.regalCameraCaptureFailed()")
        home.wait_for();assert page.locator('#photo.regal-camera').count()==0
        # Actual contact attachment chooser uses the same snapshot and only
        # offers photos with safe image URLs (legacy unavailable tile excluded).
        home.get_by_role('button',name='Контакты',exact=True).click();root.locator('.newphone__contacts_element').filter(has_text='Тест Контакт').click()
        root.get_by_role('button',name='Изменить',exact=True).click();avatar=root.get_by_role('button',name='Изменить фото контакта');avatar.click()
        picker=root.locator('.regal-gallery-picker');picker.wait_for();picker.get_by_role('button',name='Выбрать из галереи').click()
        picker.locator('.regal-picker-grid button').first.wait_for();assert picker.locator('.regal-picker-grid button').count()==2
        picker.locator('.regal-picker-grid button').first.click();picker.wait_for(state='detached')
        assert 'midnight.png' in avatar.get_attribute('style')
        # Cancellation leaves previous selected image in the current edit.
        avatar.click();picker.get_by_role('button',name='Сделать фото').click();page.locator('#photo.regal-camera').wait_for()
        page.evaluate("window.events.callEvent('camera.close',false)");page.locator('#photo.regal-camera').wait_for(state='detached')
        assert 'midnight.png' in avatar.get_attribute('style')
        root.get_by_role('button',name='Главный экран телефона',exact=True).click();home.wait_for()
        home.get_by_role('button',name='Галерея',exact=True).click();tiles.first.wait_for()
        page.evaluate("window.charStore.charUUID(88);window.regalPhoneGallery.replace(77,window.__galleryRows)")
        app.get_by_text('Не удалось загрузить фото',exact=True).wait_for();assert tiles.count()==0
        app.get_by_role('button',name='Повторить',exact=True).click();tiles.first.wait_for();assert tiles.count()==1
        assert tiles.first.locator('img').get_attribute('src')=='https://i.imgur.com/other.png'
        assert not errors,errors
        print(f'PASS {width}x{height}: grouped actual photos, no external unsafe URL, full uncropped viewer, exact deletion ack, camera failure and contact picker')
        page.close()
    browser.close()
