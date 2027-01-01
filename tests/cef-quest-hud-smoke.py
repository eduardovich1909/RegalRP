"""Actual packaged CEF, shared quest store and native marker bridge."""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright
url=os.environ.get('REGAL_CEF_PREVIEW_URL','http://127.0.0.1:8896/')
assert urlparse(url).hostname in ('127.0.0.1','localhost')
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get('REGAL_CHROMIUM_PATH'),headless=True,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu'])
    page=browser.new_page(viewport={'width':1920,'height':1080})
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    page.route('**/*',lambda route:route.continue_() if route.request.url.startswith(url) or route.request.url.startswith('data:') else route.abort())
    page.add_init_script("window.name='regal-preview';window.__regalCalls=[];window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...x)=>window.__regalCalls.push(x),invoke:()=>{}};")
    page.goto(url,wait_until='domcontentloaded',timeout=60000)
    page.wait_for_function("typeof window.router==='object'&&typeof window.questStore==='object'&&typeof window.hudStore==='object'")
    page.evaluate("window.FadeScreen(false,0);window.router.setHud();window.hudStore.isHudVisible(true);window.hudStore.isPlayer(true);window.hudStore.isHelp(true);window.questStore.selectQuest('npc_zdobich');window.keysStore.updateName(63,113);window.keysStore.updateName(12,73);window.__regalCalls=[];")
    def snapshot(line=7,stage=0,complete=False,empty=False):
        rows=[] if empty else [dict(ActorName='npc_zdobich',Line=line,Stage=stage,Status=1,Complete=complete)]
        page.evaluate("rows=>window.questStore.init(JSON.stringify(rows))",rows)
    def calls():
        return page.evaluate("window.__regalCalls.filter(x=>x[0]==='client.quest.selectQuest.Clear'||x[0]==='client.quest.selectQuest.Add')")
    objective=page.locator('.regal-quest-objective')
    snapshot(stage=1)
    objective.filter(has_text='Получить лицензию').wait_for()
    assert page.locator('.regal-quest-title').inner_text()=='Почти Вин Дизель'
    assert page.locator('.regal-quest-hint span').inner_text()=='F2'
    assert '2/3' in page.locator('[data-quest-stage]').inner_text()
    assert calls()==[['client.quest.selectQuest.Clear'],['client.quest.selectQuest.Add','npc_zdobich',False]],calls()
    snapshot(stage=1,complete=True)
    objective.filter(has_text='Вернуться к Дебичу').wait_for()
    assert calls()[-2:]==[['client.quest.selectQuest.Clear'],['client.quest.selectQuest.Add','npc_zdobich',True]],calls()
    before=len(calls())
    page.evaluate("window.charStore.charName('Kirill Derevtsov');window.charStore.charLVL(0);window.router.updateStatic('PlayerGameMenu')")
    page.get_by_role('button',name='Задания',exact=True).click()
    page.get_by_text('Почти Вин Дизель',exact=True).last.wait_for()
    assert page.locator('.regal-quest-step.done').count()==2
    assert 'Вернуться к Дебичу' in page.locator('.regal-quest-step.current').inner_text()
    assert len(calls())==before,calls()
    snapshot(empty=True)
    page.get_by_text('Нет активных заданий',exact=True).wait_for()
    assert calls()[-1]==['client.quest.selectQuest.Clear']
    page.evaluate("window.router.setHud()")
    objective.wait_for(state='detached',timeout=5000)
    snapshot(line=2,stage=1,complete=True)
    objective.filter(has_text='Вернуться к Дебичу').wait_for()
    snapshot(empty=True)
    objective.wait_for(state='detached',timeout=5000)
    assert not errors,errors
    print('PASS actual packaged HUD/F2 shared objective, completion, marker ownership and empty snapshots')
    browser.close()
