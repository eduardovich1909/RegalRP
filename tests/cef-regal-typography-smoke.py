"""Actual packaged typography. Optional user-supplied fonts stay browser-local.
No private font is copied into sources, built assets, screenshots as a font file,
or the public test fixture. Only the independent screenshot is deliverable."""
import os,base64
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
URL=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8919/')
assert urlparse(URL).hostname in ('127.0.0.1','localhost')
out=Path(os.environ['REGAL_TYPOGRAPHY_SHOTS']) if os.environ.get('REGAL_TYPOGRAPHY_SHOTS') else None
if out:out.mkdir(parents=True,exist_ok=True)
private=[]
for weight,var in [(400,'REGAL_PRIVATE_FONT_REGULAR'),(600,'REGAL_PRIVATE_FONT_SEMIBOLD'),(700,'REGAL_PRIVATE_FONT_BOLD')]:
    if os.environ.get(var):
        font=Path(os.environ[var])
        assert font.is_file() and font.stat().st_size<=5*1024*1024
        private.append({'weight':str(weight),'bytes':base64.b64encode(font.read_bytes()).decode('ascii')})
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    for w,h in [(1920,1080),(1280,1024)]:
        for use_private in ([False,True] if private else [False]):
            page=browser.new_page(viewport={'width':w,'height':h})
            errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
            page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith('data:') else route.abort())
            page.add_init_script("""window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...a)=>window.__regalCalls.push(a),invoke:()=>{}};""")
            page.goto(URL,wait_until='domcontentloaded',timeout=60000)
            page.wait_for_function("typeof window.router==='object'&&typeof window.onlineRewardStore==='object'&&typeof window.charStore==='object'")
            if use_private:
                # Explicit FontFace instances from in-memory user-provided
                # bytes. Never requests a remote URL or writes a client asset.
                statuses=page.evaluate("""async faces=>{
                    const loaded=[];
                    for(const item of faces){
                        const bytes=Uint8Array.from(atob(item.bytes),x=>x.charCodeAt(0));
                        const face=new FontFace('Proxima Nova',bytes.buffer,{style:'normal',weight:item.weight});
                        await face.load();document.fonts.add(face);
                        loaded.push([face.family,face.weight,face.status]);
                    }
                    await document.fonts.ready;return loaded;
                }""",private)
                assert all(s==['Proxima Nova',f['weight'],'loaded'] for s,f in zip(statuses,private)),statuses
            page.evaluate("""window.FadeScreen(false,0);window.router.setHud();
                window.hudStore.isHudVisible(true);window.hudStore.isPlayer(true);window.hudStore.isHelp(true);
                window.charStore.charUUID(77);window.charStore.charName('Иван Тестов');
                window.keysStore.updateName(63,113);window.keysStore.updateName(62,114);window.keysStore.updateName(12,73);window.keysStore.updateName(9,69);window.keysStore.updateName(30,38);
                window.questStore.selectQuest('npc_zdobich');window.questStore.init(JSON.stringify([{ActorName:'npc_zdobich',Line:7,Stage:1,Status:1,Complete:false}]));
                window.charStore.charMoney(2450);window.charStore.charBankMoney(38500);window.hudStore.worldWeather('CLEAR');
                window.onlineRewardStore.set(JSON.stringify({pinned:true,state:{uuid:77,rewardDay:'2027-01-02',activeMilliseconds:7140000,firstClaimed:false,secondClaimed:false,active:true,resetUtc:'2027-01-03T03:00:00Z',enabled:true}}));
            """)
            page.evaluate("([w,h])=>{window.hud.updateSafeZone(w,h,.96,w/h);window.hud.updateMapWidth(w/(4*(w/h)));window.hudStore.greenZone(true)}",[w,h])
            daily=page.locator('.regal-online-reward-title');daily.wait_for()
            page.wait_for_timeout(500)
            family=daily.evaluate("e=>getComputedStyle(e).fontFamily")
            assert 'Proxima Nova' in family and 'Regal Inter' in family,family
            cdp=page.context.new_cdp_session(page)
            cdp.send('DOM.enable');cdp.send('CSS.enable')
            def actual_fonts(selector):
                doc=cdp.send('DOM.getDocument')['root']['nodeId']
                node=cdp.send('DOM.querySelector',{'nodeId':doc,'selector':selector})['nodeId']
                assert node,selector
                return cdp.send('CSS.getPlatformFontsForNode',{'nodeId':node})['fonts']
            actual=actual_fonts('.regal-online-reward-title')
            assert any(f['glyphCount']>0 and (('proxima' if use_private else 'inter') in (f['familyName']+' '+f.get('postScriptName','')).lower()) for f in actual),actual
            if out:
                label='ЛОКАЛЬНЫЙ ПРОСМОТР • Proxima Nova '+('Regular + Semibold' if len(private)>=2 else 'Regular') if use_private else 'ТЕСТ • Inter (резервный шрифт)'
                if use_private and not any(f['weight']=='700' for f in private):label+=' • Bold без отдельного файла'
                page.add_style_tag(content="""#hudevo.regal-game-hud{background-image:url('/src/views/player/help/images/lawn.jpg')!important;background-size:cover!important;background-position:center!important}#hudevo.regal-game-hud .hudevo__map{background:#121718 url('/src/views/player/hudevo/phonenew/components/map/map2.jpg') 47% 60%/1200px auto no-repeat;outline:1px solid #ffffff50}""")
                page.evaluate("""label=>{const note=document.createElement('div');note.textContent=label;note.id='regal-typography-preview-note';note.style.cssText='position:fixed;top:12px;left:50%;transform:translateX(-50%);padding:5px 10px;background:#111d;color:#fff;font:600 12px var(--regal-ui-font);z-index:99999;pointer-events:none;white-space:nowrap';document.body.append(note)}""",label+' • макет радара')
                page.evaluate("async()=>{for(const src of ['/src/views/player/help/images/lawn.jpg','/src/views/player/hudevo/phonenew/components/map/map2.jpg']){const img=new Image();img.src=src;await img.decode().catch(()=>{});}}")
                page.wait_for_timeout(350)
                page.screenshot(path=str(out/f'typography-{"proxima-private" if use_private else "fallback"}-hud-{w}.png'))
                page.evaluate("document.getElementById('regal-typography-preview-note').remove()")
            page.evaluate("""window.charStore.charData(JSON.stringify({UUID:77,Name:'Иван Тестов',Login:'preview_user',VipLvl:2,VipDate:'2027-01-15',Warns:1,Unwarn:'2027-01-15',LVL:5,EXP:16,Gender:true,WorkID:3,Money:2450,BankMoney:38500,Sim:123456,Bank:654321,WeddingName:'Нет',CreateDate:'2026-10-10',TodayTime:125,MonthTime:600,YearTime:1400,TotalTime:2500,houseId:12,houseCash:'$500 / $1000',houseCopiesHour:'$25',houseType:'Средний класс',housePaid:20,maxcars:3,BizId:3,BizCash:'$50 / $1000',BizCopiesHour:'$10',BizPaid:5,Licenses:[1,1,0,0,0,0,0,1,0],jobSkillsInfo:[{name:'Таксист',currentLevel:2,current:200,nextLevel:1000}]}));window.charStore.charLVL(5);window.charStore.charEXP(16);window.charStore.charWorkID(3);window.router.updateStatic('PlayerGameMenu')""")
            shell=page.locator('.regal-character-shell');shell.wait_for()
            nav=page.locator('.regal-character-nav.active')
            assert 'Proxima Nova' in nav.evaluate("e=>getComputedStyle(e).fontFamily")
            page.wait_for_timeout(500)
            f2fonts=actual_fonts('.regal-character-nav.active')
            assert any(f['glyphCount']>0 and (('proxima' if use_private else 'inter') in (f['familyName']+' '+f.get('postScriptName','')).lower()) for f in f2fonts),f2fonts
            if out:
                page.evaluate("""label=>{const note=document.createElement('div');note.textContent=label;note.style.cssText='position:fixed;top:8px;left:50%;transform:translateX(-50%);padding:5px 10px;background:#111d;color:#fff;font:600 12px var(--regal-ui-font);z-index:99999;pointer-events:none;white-space:nowrap';document.body.append(note)}""",label)
                page.screenshot(path=str(out/f'typography-{"proxima-private" if use_private else "fallback"}-f2-{w}.png'))
            # Glyph font must still be declared on an actual icon probe.
            icon=page.evaluate("""()=>{const i=document.createElement('span');i.className='inv-item-cap';document.body.append(i);const f=getComputedStyle(i,':before').fontFamily;i.remove();return f}""")
            assert 'inv-item' in icon,icon
            assert not errors,errors
            print(f'PASS {w}×{h} {"private supplied Proxima" if use_private else "Inter fallback"}: HUD {actual} / F2 {f2fonts}; icon family {icon}')
            page.close()
    browser.close()
