"""Offline regression checks. Every application and file here is a fixture."""
from datetime import datetime
from playwright.sync_api import sync_playwright
from ui_check import INIT, URL, CONFIG, INDEX, dispatch

def run(browser):
    errors=[]
    context=browser.new_context(locale="zh-CN", offline=True, timezone_id="Asia/Shanghai", reduced_motion="reduce")
    index=dict(INDEX, files=[dict(name=f"Outline {i}.txt",kind=".txt") for i in range(50)], phonetic={"Note":"biji bj"})
    pages=[]
    for role in ("main","side"):
        p=context.new_page()
        p.set_viewport_size(dict(width=1920 if role=="main" else 1080,height=1080 if role=="main" else 1920))
        p.set_default_timeout(4000)
        p.on("pageerror",lambda e:errors.append(str(e)))
        p.clock.set_fixed_time(datetime.fromisoformat("2026-04-18T23:59:57+08:00"))
        p.add_init_script(INIT)
        p.goto(URL+"?screen="+role)
        dispatch(p,"boot",dict(primary=role=="main",device=role,settings=CONFIG,index=index,data={},
                               tools=dict(available=True,hotkey="K",folders=["Samples"],cloud=False)))
        p.wait_for_function("()=>deskReport().ready")
        pages.append(p)
    m,s=pages
    m.bring_to_front()
    m.locator(".weatherbtn").click()
    assert m.locator("#cityQuery").is_visible()
    assert not m.evaluate("messages.some(m=>m.op==='cityFind')")
    m.keyboard.press("Escape")
    m.keyboard.press("/")
    search=m.locator(".launchSearch input")
    search.fill("Outline 23")
    assert m.locator(".launchResults [data-file]").count()==1
    search.fill("bj")
    search.press("Enter")
    req=m.evaluate("messages.at(-1)")
    assert req["op"]=="windows" and req["key"]=="Note"
    rows=[dict(slot=i,group=i//3+1,local=i<3,tab=True,title="Window "+str(i),screen="主屏" if i<3 else "副屏") for i in range(6)]
    dispatch(m,"windows",dict(request=req["value"],app="Note",rows=rows))
    m.locator(".pickSearch input").fill("副屏")
    assert m.locator(".pickRow:visible").count()==3
    m.locator(".pickSearch input").fill("")
    m.locator(".localFilter").click()
    assert m.locator(".pickRow:visible").count()==3
    m.locator(".localFilter").click()
    m.locator("[data-move]").click()
    assert m.evaluate("messages.at(-1).op==='windowTool' && messages.at(-1).value===3")
    dispatch(m,"moved",True)
    m.locator("#dock [data-action=stack]").click()
    area=m.locator(".deskStack .filesIn")
    area.evaluate("a=>a.scrollTop=a.scrollHeight")
    top=area.evaluate("a=>a.scrollTop")
    dispatch(m,"catalog",dict(index,files=index["files"]+[dict(name="extra.txt",kind=".txt")]))
    assert top>0 and abs(area.evaluate("a=>a.scrollTop")-top)<3
    m.locator(".fileQuery").fill("Outline 23")
    m.locator(".fileQuery").press("ArrowDown")
    m.keyboard.press("Space")
    assert m.evaluate("messages.at(-1).op==='filePreview' && messages.at(-1).key==='Outline 23.txt'")
    m.keyboard.press("Escape")
    dispatch(m,"rest",True)
    dispatch(m,"config",dict(CONFIG,current=3))
    m.wait_for_timeout(300)
    assert m.evaluate("deskReport().appliedWall")!=3
    dispatch(m,"rest",False)
    m.wait_for_function("()=>deskReport().appliedWall===3")
    m.locator(".status .control").click()
    m.locator(".toolsEntry").click()
    m.locator("[data-x=schedule]").click()
    m.locator(".phase [data-plan]").first.click()
    m.locator("[data-x=saveSchedule]").click()
    assert m.evaluate("messages.at(-1).value.playlists[0].length===1")
    s.bring_to_front()
    s.locator(".brief [data-action=quicktask]").click()
    s.locator("#taskName").fill("Long title "*6)
    s.clock.set_fixed_time(datetime.fromisoformat("2026-04-19T00:00:03+08:00"))
    s.wait_for_function("()=>dayKey(today)==='2026-04-19'")
    s.locator("#taskName").press("Enter")
    assert s.evaluate("toDos['2026-04-18'][0].name.length===65")
    s.locator("#tasks [data-remove]").first.click()
    s.locator("#undoToast").click()
    assert s.locator("#tasks [data-task]").count()==1
    s.locator("#tasks [data-edit]").first.click()
    s.locator("[data-x=today]").click()
    s.locator("#taskAt").fill("09:30")
    s.locator("[data-action=newtask]").click()
    assert s.evaluate("toDos['2026-04-19'][0].alarm>Date.now()")
    s.locator("#tasks [data-edit]").first.click()
    s.locator("[data-x=taskFocus]").click()
    s.clock.set_fixed_time(datetime.fromisoformat("2026-04-19T00:07:03+08:00"))
    s.wait_for_function("()=>remaining===1080")
    s.locator("#session").click()
    s.locator("[data-length='25']").click()
    assert s.evaluate("remaining===1080 && !!focusEnd")
    s.locator("[data-x=extend]").click()
    assert s.evaluate("remaining===1380 && !!focusEnd")
    s.locator("[data-x=doneFocus]").click()
    assert s.evaluate("toDos['2026-04-19'][0].done")
    s.locator('#sideDock [data-app="Audio"]').click(button="right")
    s.locator("[data-fix]").click()
    assert s.evaluate("messages.some(m=>m.op==='save'&&m.key==='desk-side'&&m.value.side.length===0)")
    assert s.locator("#player [data-action=wallpause]").inner_text()=="暂停轮换"
    assert not errors,errors
    context.close()
    print("Productivity checks passed on both screens")

if __name__=="__main__":
    with sync_playwright() as pw:
        b=pw.chromium.launch(channel="msedge",headless=True,args=["--disable-background-networking"])
        try:run(b)
        finally:b.close()
