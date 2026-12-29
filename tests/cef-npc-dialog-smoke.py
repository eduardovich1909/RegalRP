"""CEF NPC interaction and responsive visual-contract smoke test.

Build CEF, serve client_packages/interface on localhost, then run this test.
Only the RAGE client event boundary is mocked; the actual router and Svelte
quest data/component are exercised with real clicks/keyboard.
"""
import os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

URL=os.environ.get("REGAL_CEF_PREVIEW_URL","http://127.0.0.1:8888/")
assert urlparse(URL).hostname in ("127.0.0.1","localhost")
FIRST="Приветик! Ты тут недавно?"
SECOND="Начнем с игрового меню:"
THIRD="Теперь поговорим про инвентарь"
INIT="""window.name='regal-preview';window.__regalCalls=[];
window.mp={events:{add:()=>{},remove:()=>{}},trigger:(...args)=>window.__regalCalls.push(args),invoke:()=>{}};"""

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ.get("REGAL_CHROMIUM_PATH","/usr/bin/chromium"),headless=True,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu"])
    page=browser.new_page(viewport={"width":1920,"height":1080})
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.route("**/*",lambda route: route.continue_() if route.request.url.startswith(URL) or route.request.url.startswith("data:") else route.abort())
    page.add_init_script(INIT)
    page.goto(URL,wait_until="domcontentloaded",timeout=60000)
    page.wait_for_function("typeof window.router === 'object'")
    def open_quest(q=0,status=0,compility=0,actor="npc_zdobich"):
        page.evaluate("""([actor,q,status,compility])=>{window.router.setHud();window.__regalCalls=[];window.FadeScreen(false,0);window.router.setView('QuestsDialog',{aName:actor,qId:q,status,compility});}""",[actor,q,status,compility])
        page.locator("#questsnewdialog").wait_for(timeout=10000)
    def calls(name):
        return page.evaluate("name=>window.__regalCalls.filter(x=>x[0]===name)",name)
    open_quest()
    assert page.get_by_text(FIRST,exact=False).count()==1,"NPC text is duplicated"
    assert page.locator("#questsnewdialog .sliderbigicon").count()==0,"obsolete large circular icon"
    dialog=page.locator("#questsnewdialog")
    assert dialog.get_by_role("button",name="Да, конечно",exact=True).count()==1
    assert dialog.get_by_role("button",name="Уйти.",exact=True).count()==1
    page.keyboard.press("ArrowRight")
    assert dialog.get_by_role("button",name="Уйти.",exact=True).get_attribute("aria-pressed")=="true"
    page.keyboard.press("ArrowLeft")
    page.keyboard.press("Enter")
    page.get_by_text(SECOND,exact=False).wait_for()
    assert page.get_by_text(SECOND,exact=False).count()==1
    assert len(calls("sounds.playQuest"))==2,"transition duplicated or lost"
    dialog.get_by_role("button",name="Предыдущая реплика").click()
    page.get_by_text(FIRST,exact=False).wait_for()
    assert page.get_by_text(FIRST,exact=False).count()==1
    assert dialog.get_by_role("button",name="Ок...",exact=True).count()==0,"current response remained active against old text"
    dialog.get_by_role("button",name="К текущей реплике").click()
    page.get_by_text(SECOND,exact=False).wait_for()
    dialog.get_by_role("button",name="Ок...",exact=True).click()
    page.get_by_text(THIRD,exact=False).wait_for()
    # Native focused button Enter must not also trigger global Enter.
    answer=dialog.get_by_role("button",name="Да, конечно",exact=True)
    answer.focus();page.keyboard.press("Enter")
    assert calls("client.quest.take")==[["client.quest.take",0]]
    assert len(calls("sounds.stopQuest"))==1
    print("PASS single text, choice navigation, history, native keyboard and take event")

    open_quest(2,1,0)
    assert page.get_by_text("Кажется, ты ещё не разобрался",exact=False).count()==1
    page.keyboard.press("Escape")
    assert calls("client.quest.close")==[["client.quest.close"]]
    open_quest(2,0,0)
    assert page.get_by_text(THIRD,exact=False).count()==1,"error branch mutated source quest text"
    dialog.get_by_role("button",name="Закрыть диалог").click()
    assert calls("client.quest.close")==[["client.quest.close"]]
    print("PASS error branch does not mutate shared data, Escape and clickable close")

    open_quest(2,1,1)
    assert page.get_by_text("Отлично, ты молодец!",exact=True).count()==1
    dialog.get_by_role("button",name="Спасибо, есть еще что нибудь для меня?",exact=True).click()
    assert dialog.count()==0,"reward transition did not leave NPC dialog"
    page.keyboard.press("Enter")
    page.get_by_text("Отлично! Инвентарь",exact=False).wait_for()
    assert calls("client.quest.perform")==[["client.quest.perform",False]]
    print("PASS reward, perform(false), continued quest")
    open_quest(0,0,0,"npc_lawnmower")
    dialog.get_by_role("button",name="Арендовать рабочее авто.",exact=True).click()
    assert calls("client.quest.action")==[["client.quest.action",True]]
    open_quest(0,0,0,"npc_carevac")
    dialog.get_by_role("button",name="Забрать транспортное средство",exact=True).click()
    assert calls("client.quest.perform")==[["client.quest.perform",True]]
    print("PASS terminal action and perform(true)")
    open_quest(0,0,0,"npc_fracsheriff")
    assert dialog.locator(".npc-dialog__answer").count()==6
    print("PASS six-option dialogue")
    open_quest(2)
    for w,h in [(1920,1080),(1280,720),(1280,1019),(1024,576),(800,600)]:
        page.set_viewport_size({"width":w,"height":h})
        panel=dialog.locator(".npc-dialog__panel")
        panel.wait_for()
        box=panel.bounding_box()
        assert box["x"]>=0 and box["y"]>=0 and box["x"]+box["width"]<=w+1 and box["y"]+box["height"]<=h+1,(w,h,box)
        assert dialog.get_by_role("button",name="Да, конечно",exact=True).is_visible()
        assert dialog.get_by_role("button",name="Закрыть диалог").is_visible()
        assert "Regal Inter" in panel.evaluate("el=>getComputedStyle(el).fontFamily")
        assert panel.evaluate("el=>el.scrollWidth<=el.clientWidth+1")
        if w==1280 and h==720:
            message=dialog.locator(".npc-dialog__message")
            assert message.evaluate("el=>el.scrollHeight>el.clientHeight")
            message.hover();page.mouse.wheel(0,650);page.wait_for_timeout(120)
            assert message.evaluate("el=>el.scrollTop>0"),"long dialogue cannot scroll"
            assert dialog.get_by_role("button",name="Да, конечно",exact=True).is_visible()
        print(f"PASS responsive {w}×{h}")
    assert not errors,errors
    browser.close()
