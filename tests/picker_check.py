"""Exercise both Dock instances using synthetic titles and a mock native bridge only."""
from ui_check import sync_playwright, CONFIG, INDEX, INIT, URL, dispatch

def last(p):
    return p.evaluate("messages.at(-1)")

def check(p, dock, app):
    p.bring_to_front()
    icon = p.locator(f'{dock} [data-app="{app}"]')
    def request():
        icon.click()
        m = last(p)
        assert m["op"] == "windows" and m["key"] == app and m["value"] > 0, m
        assert icon.get_attribute("aria-busy") == "true"
        return m["value"]
    def reply(n, rows):
        dispatch(p, "windows", {"request": n, "app": app, "rows": rows})

    rows = [dict(slot=i, group=i//5+1, title=f"Example page {i:02}", screen="主屏" if i<5 else "副屏",
                 tab=True, minimized=i>=5, selected=i%5==0) for i in range(13)]
    rows[1]["title"] = 'Demo <tag> & "example"'
    rows[2]["title"] = "测试" * 120
    rows[-1].update(tab=False, selected=False, group=4)
    row = p.locator(".pickRow")
    n = request()
    reply(n, [])
    assert not row.count() and not icon.get_attribute("aria-busy")
    assert last(p)["op"] == "windows"
    # A delayed result is ignored after a newer click or a cancellation.
    old = request()
    n = request()
    reply(old, rows)
    assert not row.count()
    dispatch(p, "windows", {"request": n, "app": "Another", "rows":rows})
    assert not row.count()
    reply(n, rows)
    assert row.count() == len(rows)
    assert icon.get_attribute("aria-expanded") == "true"
    assert p.locator(".pickGroup").count() == 4
    assert p.locator(".pickRow[aria-current]").count()==3
    assert not p.locator("tag").count() and row.nth(1).locator("b").inner_text()==rows[1]["title"]
    assert row.nth(2).locator("b").evaluate("b=>b.scrollWidth>b.clientWidth")
    assert p.locator(".windowPicker").evaluate("""box=>{
      const r=box.getBoundingClientRect();
      return r.left>=0&&r.right<=innerWidth+1&&r.top>=0&&r.bottom<=innerHeight
          &&box.scrollWidth<=box.clientWidth+1;
    }""")
    assert p.evaluate("!JSON.stringify(deskReport()).includes('Example page')")
    field = p.locator(".pickSearch input")
    field.fill("not found")
    assert p.locator(".pickGroup:visible").count()==0 and p.locator(".pickScroll p").is_visible()
    p.keyboard.press("Enter")
    assert last(p)["op"]=="windows"
    field.fill("page 09")
    assert p.locator(".pickRow:visible").count()==1
    p.keyboard.press("Enter")
    assert last(p) == dict(op="activateWindow",key=str(n),value=9)
    assert not row.count() and not icon.get_attribute("aria-expanded")
    assert not p.evaluate("n=>messages.some(m=>m.op==='dismissWindows'&&m.key===String(n))",n)
    assert not p.evaluate("JSON.stringify(messages).includes('Example page')")
    n = request()
    reply(n,rows)
    p.keyboard.press("ArrowUp")
    assert p.evaluate("document.activeElement.dataset.windowSlot")=="12"
    p.keyboard.press("ArrowDown")
    assert p.evaluate("document.activeElement.dataset.windowSlot")=="0"
    p.keyboard.press("ArrowDown")
    p.keyboard.press("Enter")
    assert last(p) == dict(op="activateWindow",key=str(n),value=1)
    folders = [dict(slot=i, group=i+1, title="Folder "+str(i), screen="主屏", tab=False,
                    minimized=i==1, selected=False) for i in range(3)]
    n=request()
    reply(n,folders)
    assert row.count()==3 and not field.count()
    assert p.locator(".pickCaption").count()==0 and "已最小化" in row.nth(1).inner_text()
    row.nth(2).click()
    assert last(p)==dict(op="activateWindow",key=str(n),value=2)
    n=request()
    reply(n,rows)
    p.keyboard.press("Escape")
    assert not row.count() and last(p)==dict(op="dismissWindows",key=str(n),value="")
    n=request()
    p.keyboard.press("Escape")
    reply(n,rows)
    assert not row.count() and last(p)["op"]=="dismissWindows"
    n=request()
    reply(n,rows)
    p.mouse.click(10,10)
    assert not row.count() and last(p)["op"]=="dismissWindows"
    n=request()
    reply(n,rows)
    dispatch(p,"rest",True)
    assert not row.count() and last(p)["op"]=="dismissWindows"
    dispatch(p,"rest",False)
    n=request()
    reply(n,rows)
    p.locator(".pickNew").click()
    assert not row.count() and last(p)==dict(op="open",key=app,value="new")
    icon.click(modifiers=["Shift"])
    assert last(p)==dict(op="open",key=app,value="new")
    if dock=="#dock":
        p.locator('#dock [data-app="文件资源管理器"]').click()
        assert last(p)["op"]=="windows"
        p.keyboard.press("Escape")
        p.locator('#dock [data-app="回收站"]').click()
        assert last(p)==dict(op="open",key="回收站",value="")
        p.locator("#dock [data-action=stack]").click()
        assert p.locator(".filepop:not(.windowPicker)").count()==1
        p.keyboard.press("Escape")
    assert not p.evaluate("messages.some(m=>m.op==='error')")
    print("Picker checks passed",dock)

def run(browser):
    errors=[]
    ctx=browser.new_context(locale="zh-CN", reduced_motion="reduce", offline=True)
    for role,dock,app,w,h in [("main","#dock","Note",1600,900),("side","#sideDock","Audio",900,1600)]:
        p=ctx.new_page()
        p.on("pageerror",lambda error: errors.append(str(error)))
        p.set_default_timeout(5000)
        p.set_viewport_size({"width":w,"height":h})
        p.add_init_script(INIT)
        p.goto(URL+"?screen="+role)
        dispatch(p,"boot",dict(settings=CONFIG,index=INDEX,data={},primary=role=="main",
                               shortcut=False,weather=None,media=None))
        p.wait_for_function("()=>window.deskReport?.().ready===true")
        try:
            check(p,dock,app)
        finally:
            assert not errors,errors
    ctx.close()

if __name__=="__main__":
    with sync_playwright() as pw:
        b=pw.chromium.launch(channel="msedge",headless=True,args=["--no-first-run","--disable-background-networking"])
        try:
            run(b)
        finally:
            b.close()
