"""Actual packaged CEF, simulated authoritative native weather snapshots (no live server)."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8898/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
snapshot=os.environ.get('REGAL_WEATHER_SNAPSHOT_DIR')
if snapshot:Path(snapshot).mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for width,height in [(1920,1080),(1280,1024)]:
        page=browser.new_page(viewport={'width':width,'height':height})
        errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
        page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
        page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];
        const slots=Array.from({length:12},(_,i)=>({start:1800001800+i*1800,weatherId:i%7+1,hour:(16+Math.floor(i/2))%24,minute:i%2*30,temp:i-3}));
        const dates=['2026-12-31','2027-01-01','2027-01-02','2027-01-03','2027-01-04','2027-01-05','2027-01-06'];
        const days=dates.map((date,i)=>({date,weekday:(4+i)%7,weatherId:2+i%4,min:-4+i,max:8+i,complete:i>0,samples:i>0?48:17}));
        window.__weatherForecast={version:1,revision:1,serverUnix:1800000000,today:dates[0],overrideActive:false,current:{weatherId:2,hour:15,minute:50,temp:0},slots,days};
        window.__weatherLegacy=[{weatherId:1,hour:15,minute:30,temp:0},{weatherId:2,hour:16,minute:0,temp:-1}];
        window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>{
        window.__regalCalls.push(args);
        if(args[0]!=='__rpc:process')return;
        const req=JSON.parse(args[1]);if(!req.req)return;
        const values={
            'rpc.phone.isCall':false,'rpc.phone.settings.wallpaper':'','rpc.phone.getMessages':'[]','rpc.phone.getRecents':'[]',
            'rpc.phone.getCurrentWeather':JSON.stringify(window.__weatherForecast?.current||window.__weatherLegacy[0]||null),
            'rpc.phone.getWeatherForecast':JSON.stringify(window.__weatherForecast),
            'rpc.phone.getWeather':JSON.stringify(window.__weatherLegacy)
        };
        if(Object.hasOwn(values,req.name))setTimeout(()=>window['__rpc:process'](JSON.stringify({ret:1,id:req.id,env:'client',res:values[req.name]})),0);
        },invoke:()=>{}};""")
        page.goto(URL,wait_until='domcontentloaded',timeout=60000)
        page.wait_for_function("typeof window.router==='object'")
        page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.charStore.charName('Weather Test');window.serverStore.serverDateTime('2026-12-31T15:50:00+07:00');window.hudStore.isHudNewPhone(true)")
        root=page.locator('#newphone .newphone__image')
        lock=root.locator('.regal-phone-lock')
        lock.get_by_text('0°',exact=True).wait_for()
        lock.get_by_role('button',name='Разблокировать телефон',exact=True).click()
        widget=root.locator('.regal-weather-widget')
        widget.get_by_text('0°',exact=True).wait_for()
        assert widget.get_by_text('Облачно',exact=True).count()==1
        assert widget.get_attribute('aria-label')=='Открыть погоду'
        widget.click()
        weather=root.locator('.regal-weather-screen')
        weather.locator('.regal-weather-temp').filter(has_text='0°').wait_for()
        assert weather.locator('.weather-day').count()==7
        assert weather.locator('.weather-slot').count()==13
        assert weather.get_by_text('Сегодня',exact=True).count()==1
        assert weather.get_by_text('частично',exact=True).count()==1
        assert weather.get_by_text('−4°',exact=True).first.is_visible()
        assert 'Доступный прогноз:' in weather.locator('.weather-explanation').first.inner_text()
        assert weather.locator('.weather-slots').evaluate('e=>e.scrollWidth>e.clientWidth')
        assert weather.locator('.regal-weather-scroll').evaluate('e=>e.scrollWidth<=e.clientWidth+2')
        assert weather.locator('.weather-day').evaluate_all('rows=>rows.every(e=>e.scrollWidth<=e.clientWidth+2)')
        assert weather.evaluate("e=>getComputedStyle(e.querySelector('.regal-weather-sky')).backgroundImage.includes('regal-cloud-sky')")
        if snapshot:root.screenshot(path=f'{snapshot}/weather-{width}.png')
        # A pushed authoritative administrator override updates the open screen.
        page.evaluate("window.__weatherForecast={...window.__weatherForecast,revision:2,overrideActive:true,current:{weatherId:14,hour:15,minute:50,temp:null}};window.listernEvent('phoneWeatherForecast')")
        weather.get_by_text('Режим администратора',exact=False).wait_for()
        assert weather.locator('.regal-weather-temp').inner_text()=='—'
        assert weather.get_by_text('Будущий план действует после снятия режима.',exact=True).count()==1
        page.evaluate("window.__weatherForecast={...window.__weatherForecast,revision:3,overrideActive:false,current:{weatherId:10,hour:15,minute:50,temp:-3}};window.listernEvent('phoneWeatherForecast')")
        weather.locator('.regal-weather-temp').filter(has_text='−3°').wait_for()
        assert weather.get_attribute('data-weather')=='snow'
        # Old-server fallback honestly exposes only its short projection; no fabricated week.
        page.evaluate("window.__weatherForecast=null;window.listernEvent('phoneWeatherForecast')")
        weather.get_by_text('Нет серверного прогноза по дням.',exact=True).wait_for()
        assert weather.locator('.weather-day').count()==0
        assert weather.locator('.weather-slot').count()==2
        weather.get_by_role('button',name='Главный экран телефона',exact=True).click()
        root.locator('.regal-weather-widget').get_by_text('0°',exact=True).wait_for()
        assert not errors,errors
        print(f'PASS {width}x{height}: actual phone widget, owner weather screen, seven real server summaries, sign/zero, partial day, live override, no fabricated fallback')
        page.close()
    browser.close()
