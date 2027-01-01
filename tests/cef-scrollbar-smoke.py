"""Verify shipped global CEF CSS hides chrome while real scrolling remains usable."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8899/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1280,'height':1024})
    page.route('**/*',lambda r:r.continue_() if r.request.url.startswith(url) or r.request.url.startswith('data:') else r.abort())
    page.add_init_script("window.name='regal-preview';window.mp={events:{add:()=>{},remove:()=>{}},trigger:()=>{},invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'")
    page.evaluate("""(()=>{const s=document.createElement('style');s.textContent='#scroll-test{scrollbar-width:thin} #scroll-test::-webkit-scrollbar{width:24px;height:24px}';document.head.append(s);const pane=document.createElement('div');pane.id='scroll-test';pane.tabIndex=0;pane.style='position:fixed;top:20px;left:20px;width:220px;height:200px;overflow:auto;z-index:99999999;background:#111';const content=document.createElement('div');content.style='width:600px;height:1200px;background:#224';pane.append(content);document.body.append(pane)})()""")
    pane=page.locator('#scroll-test')
    assert pane.evaluate("e=>getComputedStyle(e).scrollbarWidth")=='none'
    assert pane.evaluate("e=>getComputedStyle(e,'::-webkit-scrollbar').display")=='none'
    assert pane.evaluate("e=>e.clientWidth===220&&e.clientHeight===200&&e.scrollHeight>e.clientHeight&&e.scrollWidth>e.clientWidth")
    pane.hover();page.mouse.wheel(0,350);page.wait_for_function("document.querySelector('#scroll-test').scrollTop>0")
    pane.focus();page.keyboard.press('End');page.wait_for_function("document.querySelector('#scroll-test').scrollTop>=900")
    pane.evaluate('e=>e.scrollLeft=150');assert pane.evaluate('e=>e.scrollLeft')==150
    pane.evaluate('e=>e.remove()');browser.close()
print('PASS packaged CEF hides scrollbar chrome; wheel, keyboard and scripted scrolling remain available')
