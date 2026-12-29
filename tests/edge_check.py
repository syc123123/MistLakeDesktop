"""Offline regression checks for physical taskbar spacing and the tools palette."""
from playwright.sync_api import sync_playwright
from ui_check import INIT, URL, CONFIG, dispatch


def check(browser, role, width, height, dpi, tray, compact):
    errors = []
    ctx = browser.new_context(locale="zh-CN", offline=True, reduced_motion="reduce",
                              device_scale_factor=dpi, viewport={"width": width, "height": height})
    try:
        page = ctx.new_page()
        page.set_default_timeout(4500)
        page.on("pageerror", lambda e: errors.append(str(e)))
        page.add_init_script(INIT)
        page.goto(URL + "?screen=" + role)
        apps = [f"Item {i}" for i in range(18)]
        index = dict(apps=apps, files=[], defaults=dict(dock=apps[:14], sidePins=apps[:6]))
        dispatch(page, "boot", dict(primary=role=="main", device=role, settings=dict(CONFIG, air=compact),
                                    index=index, data={}, tools=dict(available=True, hotkey="K",
                                    folders=["One", "Two", "Three", "Four"])))
        page.wait_for_function("()=>deskReport().ready")
        dock = page.locator("#dock" if role=="main" else "#sideDock")
        state = lambda: page.evaluate("deskReport().dockInfo")
        dispatch(page, "taskbar", {"height": 0})
        base = state()
        assert base['fits'] and not base['reserved'], base
        dispatch(page, "taskbar", {"height": tray})
        page.wait_for_timeout(530)
        raised = state()
        assert raised['fits'] and raised['bottomGap'] >= tray, raised
        assert not raised['inert'] and raised['opacity'] == 1 and raised['raised'], raised
        if role == 'side':
            player = page.locator("#sideMusic").bounding_box()
            assert player["y"]+player["height"] <= dock.bounding_box()["y"]
        dock.locator("[data-pin]").first.hover()
        dispatch(page, "taskbar", {"height": 0})
        page.wait_for_timeout(520)
        assert state()['bottomGap'] == raised['bottomGap'], state()
        page.mouse.move(8, 85)
        page.wait_for_timeout(530)
        assert state()['bottomGap'] == base['bottomGap'], state()
        dispatch(page, "rest", True)
        dispatch(page, "rest", False)
        dispatch(page, "taskbar", {"height": tray})
        page.wait_for_timeout(460)
        assert state()['bottomGap'] >= tray and not state()['inert']
        page.keyboard.press("t")
        query = page.locator('#toolQuery')
        assert query.evaluate("q=>q===document.activeElement")
        assert page.locator(".tile").count() == 12
        rect = page.locator(".toolHub").bounding_box()
        assert rect["x"] >= 0 and rect["x"]+rect["width"] <= width+1
        assert rect["y"] >= 0 and rect["y"]+rect["height"] <= height-tray/dpi+1, rect
        query.fill("歌词")
        assert page.locator(".tile").count() == 1
        page.locator("[data-tool-pin=player]").click()
        assert page.evaluate("messages.some(x=>x.op==='save'&&x.key==='toolPins'&&x.value[0]==='player')")
        page.keyboard.press("Escape")
        assert page.locator(".tile").first.get_attribute("data-x") == "player"
        query.fill("没有这个工具")
        assert page.locator("#toolEmpty").is_visible()
        query.press("Escape")
        query.fill("壁纸")
        query.press("Enter")
        assert page.locator(".phase").count() == 4
        page.locator(".sheet [data-x=hub]").click()
        dispatch(page, "pref", dict(key="toolPins", value=["shelf", "city", "shelf", "invalid"]))
        assert page.locator(".toolRow.pinned").count() == 2
        query.press("ArrowDown")
        assert page.evaluate("document.activeElement.dataset.tool==='shelf'")
        page.locator(".repairBar").click()
        assert page.evaluate("messages.at(-1).op==='repairbar'&&!panel")
        if role == "main":
            page.mouse.move(3, 22)
            dispatch(page, "taskbar", {"height": 0})
            dispatch(page, "pref", {"key": "visual", "value": {"hideDock": True}})
            page.wait_for_timeout(540)
            assert state()["opacity"] == 0
            dispatch(page, "taskbar", {"height": tray})
            page.wait_for_timeout(450)
            assert state()["opacity"] == 1 and state()["bottomGap"] >= tray
            page.wait_for_timeout(1700)
            assert state()["opacity"] == 0
        assert not errors, errors
        print("Edge and tools OK", role, width, height, dpi, tray, compact)
    finally:
        ctx.close()


if __name__ == "__main__":
    with sync_playwright() as pw:
        browser = pw.chromium.launch(channel="msedge", headless=True, args=["--disable-background-networking"])
        try:
            for case in (("main", 2560, 1440, 1, 48, True), ("side", 1440, 2560, 1, 48, True),
                         ("main", 1280, 720, 1.5, 72, False), ("side", 720, 1280, 1.5, 72, False)):
                check(browser, *case)
        finally:
            browser.close()
