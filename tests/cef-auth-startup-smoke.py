"""Packaged CEF + actual native bridge JS in a mocked local MP transport.
No live GTA/server; no real credentials. Timings are local Chromium only.
"""
import json, os, statistics, sys
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

url = os.environ.get('REGAL_CEF_PREVIEW_URL', 'http://127.0.0.1:8898/')
assert urlparse(url).hostname in ('127.0.0.1', 'localhost')
native = Path(os.environ.get('REGAL_NATIVE_BRIDGE', 'src_client/utils/cef.js')).read_text()
baseline = os.environ.get('REGAL_AUTH_BASELINE') == '1'
chromium = os.environ.get('REGAL_CHROMIUM_PATH')
mock = r"""
window.name='regal-auth-test';
window.__calls=[]; window.__commands=[]; window.__times={};
const handlers=new Map();
const gm={events:{add:(name,cb)=>handlers.set(name,cb)}};
const nativeCall=(name,...args)=>handlers.get(name)?.(...args);
window.mp={
  events:{add(){},remove(){},callRemote(...args){window.__calls.push(args)}},
  trigger:(name,...args)=>{window.__calls.push([name,...args]);setTimeout(()=>nativeCall(name,...args),0)},
  invoke(){},
  gui:{cursor:{},chat:{show(){}}},
  game:{ui:{setPauseMenuActive(){},isPauseMenuActive(){return false}}},
  browsers:{new(){return {execute(source){window.__commands.push(source);setTimeout(()=>window.eval(source),0)},markAsChat(){},destroy(){}}}}
};
const global={FadeScreen:(state,duration)=>mp.gui.emmit('window.FadeScreen('+state+','+duration+')')};
"""
post = r"""
nativeCall('client.init',1);
window.__emit=source=>mp.gui.emmit(source);
window.__native=(name,...args)=>nativeCall(name,...args);
const mode=__MODE__;
if(mode==='ready'){
  window.__emit("window.accountStore.accountIsSession(false)");
  window.__emit("window.accountStore.accountLogin('preview_account')");
}
if(mode==='queue'){
  window.__emit("window.listernEvent('queueText','Queue position 3')");
}
if(mode==='restart'){
  window.__emit("window.router.setView('PlayerRestart','Maintenance')");
}
if(mode==='ban'||mode==='kick'){
  window.__emit("window.router.close()");
  window.__emit("window.router.setPopUp('PopupMain',{Type:'"+mode+"',Title:'Connection denied',Text:'Server refusal'})");
}
let seenMount=false, seenReady=false, seenFade=false;
const observer=new MutationObserver(()=>{
  if(!seenMount && document.querySelector('.regal-figma-primary')){window.__times.mount=performance.now();seenMount=true}
  if(!seenReady && document.querySelector('.regal-figma-primary:not([disabled])')){window.__times.ready=performance.now();seenReady=true}
  if(!seenFade&&seenMount&&!document.querySelector('#fadecontainer')){window.__times.reveal=performance.now();seenFade=true}
});
observer.observe(document,{subtree:true,childList:true,attributes:true,attributeFilter:['disabled']});
"""
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=chromium,headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE localhost, EXCLUDE 127.0.0.1'])
    errors=[]
    def setup(context,mode='ready'):
        page=context.new_page()
        page.on('pageerror',lambda e: errors.append(str(e)))
        # Actual source; only the transport is mocked. External image/API requests excluded.
        page.add_init_script('(()=>{'+mock+native+post.replace('__MODE__',json.dumps(mode))+'})();')
        page.goto(url,wait_until='domcontentloaded',timeout=90000)
        page.wait_for_function("window.__calls.some(x=>x[0]==='client:AuthInit')")
        return page
    def reveal(page):
        page.wait_for_function("!document.querySelector('#fadecontainer')")
    def has_fade(page):
        return page.locator('#fadecontainer').count()==1
    def emit(page,s):
        page.evaluate("s=>window.__emit(s)",s)
    # Cold = fresh browser context; warm = reload in the same context.
    rows=[]
    for run in range(int(os.environ.get('REGAL_AUTH_RUNS','5'))):
        context=browser.new_context(viewport={'width':1920,'height':1080})
        page=setup(context)
        for state in ('cold','warm'):
            if state=='warm':
                page.reload(wait_until='domcontentloaded',timeout=90000)
            reveal(page)
            page.wait_for_function("window.__times.reveal && window.__times.ready")
            timing=page.evaluate("window.__times")
            timing.update(run=run,cache=state,ready_to_reveal=timing['reveal']-timing['ready'])
            rows.append(timing)
            print(json.dumps(timing),flush=True)
        context.close()
    if not baseline:
        context=browser.new_context(viewport={'width':1920,'height':1080})
        page=setup(context,'delayed')
        page.wait_for_function("window.__commands.includes('window.regalAuthBridgeFlushed?.()')")
        page.wait_for_timeout(1600)
        assert has_fade(page),'No server auth or queue: initial overlay must stay'
        assert page.get_by_role('button',name='Войти в игру').is_disabled()
        page.keyboard.press('e')
        page.keyboard.press('e')
        assert page.get_by_role('heading',name='ДОБРО ПОЖАЛОВАТЬ').is_visible(), 'keyboard cannot navigate hidden authentication before readiness'
        emit(page,"window.listernEvent('queueText','Queue position 2')")
        reveal(page)
        assert page.get_by_text('Queue position 2').is_visible()
        assert page.get_by_role('button',name='Войти в игру').count()==0
        emit(page,"window.listernEvent('queueText',false)")
        assert page.get_by_role('button',name='Войти в игру').is_disabled()
        emit(page,"window.accountStore.accountLogin('preview_account')")
        page.get_by_role('button',name='Войти в игру').click()
        page.get_by_role('textbox',name='Введите логин или почту').fill('preview_account')
        page.locator('input[type=password]').fill('TestSynthetic123!')
        emit(page,"window.accountStore.accountIsSession(true)")
        assert page.get_by_role('button',name='Войти',exact=True).is_disabled()
        emit(page,"window.accountStore.accountIsSession(false)")
        page.get_by_role('button',name='Войти',exact=True).click()
        assert page.evaluate("window.__calls.some(x=>x[0]==='client:OnSignInv2' && x[1]==='preview_account')")
        # Remount must not reopen an explicitly owned gameplay fade.
        emit(page,"window.FadeScreen(true,0);window.router.close()")
        page.wait_for_function("document.querySelector('#fadecontainer') && !document.querySelector('#newauthentication')")
        emit(page,"window.router.setView('PlayerAuthentication')")
        page.get_by_role('heading',name='ДОБРО ПОЖАЛОВАТЬ').wait_for()
        page.wait_for_timeout(800)
        assert has_fade(page),'Remount must not override explicit game fade'
        assert page.evaluate("window.__calls.filter(x=>x[0]==='client:AuthInit').length")==1
        emit(page,"window.FadeScreen(false,0)")
        reveal(page)
        context.close()
        for mode in ('queue','restart','ban','kick'):
            context=browser.new_context()
            page=setup(context,mode)
            reveal(page)
            assert page.get_by_text({'queue':'Queue position 3','restart':'Maintenance','ban':'Server refusal','kick':'Server refusal'}[mode]).first.is_visible()
            context.close()
        print('PASS delayed authoritative readiness, queue admission, sign-in guard, router remount, explicit game fade, restart, ban and kick routes',flush=True)
    for state in ('cold','warm'):
        group=[r for r in rows if r['cache']==state]
        if not group: continue
        print(state, {key:round(statistics.median(r[key] for r in group),1) for key in ('mount','ready','reveal','ready_to_reveal')})
    assert not errors,errors
    browser.close()
