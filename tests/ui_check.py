"""Optional integration checks. Use a fresh browser context with synthetic state only."""
from pathlib import Path
import time
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[1]
URL = (ROOT / "dist/web/app.html").as_uri()
IDS = [1,2,3,4,5,6,7,11,12,13,14,15]
APPS = ["Example Studio", "Note", "Audio", "A & B", "Example <tag>"]
INDEX = {"apps": APPS, "files": [], "defaults": {"dock": ["Note"], "sidePins": ["Audio"],
          "shelves": {"开发": ["Example Studio"]}, "aliases": {"Note": "memo"}}}
CONFIG = dict(current=1, minutes=30, group="all", ids=IDS, taskbar=True, city="", weather=False,
              air=True, ambient=True, byTime=True, saver=True, autorun=False, transitions=False,
              titles=[f"Pair {i}" for i in range(16)], next=int(time.time()*1000)+1800000, favorites=[],
              tones=[[str(i), "#afdecf", "#d6e1fb", "#0f2430"] for i in range(16)])
INIT = """window.messages=[];window.chrome??={};
Object.defineProperty(window.chrome,"webview",{value:{
postMessage(m){window.messages.push(m)},addEventListener(k,f){window.receive=f}
}});"""


def dispatch(page, name, payload):
    page.evaluate("v=>window.receive({data:{type:v[0],data:v[1]}})", [name, payload])


def run(browser):
    errors = []
    ctx = browser.new_context(locale="zh-CN", reduced_motion="reduce", offline=True)
    screens = []
    for role, w, h in (("main", 1600, 900), ("side", 900, 1600)):
        p = ctx.new_page()
        p.set_viewport_size({"width": w, "height": h})
        p.on("pageerror", lambda x: errors.append(str(x)))
        p.add_init_script(INIT)
        p.set_default_timeout(9000)
        p.goto(URL + "?screen=" + role)
        dispatch(p, "boot", dict(settings=CONFIG,index=INDEX,data={},primary=role=="main",
                                 shortcut=False,weather=None,media=None))
        p.wait_for_function("()=>window.deskReport?.().ready===true")
        assert p.evaluate("deskReport().clockVisible && deskReport().air.compact")
        assert p.evaluate("deskReport().dock===1 && deskReport().apps===5 && !deskReport().weather")
        assert not p.locator("tag").count()
        screens.append(p)
    m,s = screens
    assert s.evaluate("deskReport().air.weekOnly && deskReport().air.days===7")
    assert m.evaluate("!document.querySelector('.weatherbtn').textContent.includes('undefined')")
    m.bring_to_front()
    m.locator("#shelfTabs").hover()
    m.wait_for_function("()=>deskReport().air.shelfOpen")
    assert m.locator("#shelfgrid .appbtn").count() == 1
    m.mouse.move(900,500)
    m.wait_for_function("()=>!deskReport().air.shelfOpen")
    m.locator(".status [data-action=library]").click()
    assert m.locator(".wallPair img").count()==24
    m.wait_for_function("()=>[...document.querySelectorAll('.wallPair img')].every(i=>i.complete&&i.naturalWidth)")
    m.keyboard.press("Escape")
    m.locator("#dock [data-action=launch]").click()
    m.locator(".launchSearch input").fill("memo")
    assert m.locator(".launchResults [data-app]").count()==1
    m.keyboard.press("Escape")
    s.bring_to_front()
    s.locator("#weekDays button").first.click()
    assert s.locator("#month").is_visible()
    s.locator("[data-action=weekfold]").click()
    media=dict(title="Sample",artist="Test",engine="netease",known=True,pos=12,total=180,playing=False,
               canPrev=True,canPlay=True,canNext=True,canSeek=True,cover="",at=int(time.time()*1000))
    dispatch(s,"media",media)
    assert s.locator("#player .liveLine img").evaluate("e=>getComputedStyle(e).maxHeight")=="27px"
    for name in ("back","play","next"):
        s.locator(f"#player [data-media={name}]").click()
        assert s.evaluate("messages.at(-1).key")==name
    assert s.evaluate("deskReport().air.timeline && deskReport().air.canSeek")
    dispatch(s,"rest",True)
    assert s.evaluate("deskReport().air.resting && !deskReport().air.wantsLine")
    dispatch(s,"rest",False)
    assert s.evaluate("deskReport().air.wantsLine")
    dispatch(s,"media",None)
    for number in IDS:
        for p in screens:
            dispatch(p, "config", dict(CONFIG,current=number))
        for p,size in ((m,[3840,2160]),(s,[2160,3840])):
            p.wait_for_function("id=>deskReport().appliedWall===id",arg=number)
            state=p.evaluate("deskReport()")
            assert state["source"]==size and state["air"]["tone"]==str(number)
            assert state["broken"]==0
    for p in screens:
        dispatch(p, "catalog", {"apps":[],"files":[]})
        assert p.evaluate("deskReport().apps===0 && deskReport().dock===0")
        assert not p.evaluate("messages.filter(m=>m.op==='error').length")
    assert not errors,errors
    ctx.close()
    print("UI checks OK: 12 UHD pairs, private defaults, widgets, player and empty catalog")


if __name__=="__main__":
    with sync_playwright() as pw:
        browser=pw.chromium.launch(channel="msedge",headless=True,args=["--no-first-run",
            "--disable-background-networking","--disable-backgrounding-occluded-windows",
            "--disable-renderer-backgrounding","--disable-background-timer-throttling"])
        try:
            run(browser)
        finally:
            browser.close()
