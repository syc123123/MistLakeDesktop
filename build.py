"""Build a standalone Windows x64 distribution without reading any desktop or account data."""
from pathlib import Path
from zipfile import ZipFile
from urllib.request import urlopen
import argparse
import hashlib
import os
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
SRC, UI, OUT = ROOT / "src", ROOT / "ui", ROOT / "dist"
CACHE = ROOT / ".cache"
SDK_VERSION = "1.0.4402.50"
SDK_SHA256 = "ce932a5fc2e49a050839434eec3d31f8ff0b7cb8e2ffcc79cb541b256f4b1f2b"
SDK_URL = ("https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/"
           f"{SDK_VERSION}/microsoft.web.webview2.{SDK_VERSION}.nupkg")
DLLS = ("Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll")
MODULES = ("icons", "desktop", "panels", "drag", "live", "air", "picker", "productivity", "controls", "interaction")
STYLES = ("frame", "main", "side", "panels", "refine", "live", "air", "picker", "extras")
PAIRS = (1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15)


def restore(package):
    if not package:
        package = CACHE / f"WebView2-{SDK_VERSION}.nupkg"
        if not package.is_file():
            print("Restoring WebView2 from NuGet...", flush=True)
            with urlopen(SDK_URL, timeout=90) as response:
                data = response.read(100 * 1024 * 1024)
            if hashlib.sha256(data).hexdigest() != SDK_SHA256:
                raise SystemExit("Unexpected WebView2 package. No files extracted.")
            package.write_bytes(data)
    if hashlib.sha256(package.read_bytes()).hexdigest() != SDK_SHA256:
        raise SystemExit("WebView2 package differs from the pinned version.")
    with ZipFile(package) as sdk:
        paths = [f"lib/net462/{name}" for name in DLLS]
        paths += ["runtimes/win-x64/native/WebView2Loader.dll", "LICENSE.txt", "NOTICE.txt"]
        for name in paths:
            (OUT / Path(name).name).write_bytes(sdk.read(name))


def assemble():
    web = OUT / "web"
    web.mkdir(exist_ok=True)
    shutil.copyfile(UI / "index.html", web / "app.html")
    for ext, modules in (("js", MODULES), ("css", STYLES)):
        bundle = "\n".join((UI / f"{m}.{ext}").read_text("utf-8-sig") for m in modules)
        (web / f"app.{ext}").write_text(bundle, encoding="utf-8", newline="\n")
    if shutil.which("node"):
        subprocess.run(["node", "--check", str(web / "app.js")], check=True)
    for folder, ext in (("hd", "png"), ("thumb", "jpg")):
        (web / folder).mkdir(exist_ok=True)
        for number in PAIRS:
            for orientation in ("main", "side"):
                name = f"{number:02d}-{orientation}.{ext}"
                source, dest = ROOT / "assets" / folder / name, web / folder / name
                if not dest.exists() or source.read_bytes() != dest.read_bytes():
                    shutil.copyfile(source, dest)


def compile_native(test, test_windows=False):
    win = Path(os.environ["WINDIR"])
    fw = win / "Microsoft.NET/Framework64/v4.0.30319"
    wm = win / "System32/WinMetadata"
    csc = fw / "csc.exe"
    if not csc.is_file():
        raise SystemExit("Missing .NET Framework x64 compiler.")
    common = [str(csc), "/nologo", "/codepage:65001", "/optimize+", "/platform:x64", "/warn:4"]
    names = ("System", "System.Core", "System.Net.Http", "System.Drawing", "System.Windows.Forms",
             "System.Web.Extensions", "System.Xml")
    refs = [f"/r:{name}.dll" for name in names]
    for name in ("System.Runtime", "System.Runtime.WindowsRuntime", "System.Runtime.InteropServices.WindowsRuntime"):
        refs.append(f"/r:{fw / name}.dll")
    for name in ("WindowsBase", "UIAutomationTypes", "UIAutomationClient"):
        refs.append(f"/r:{fw / 'WPF' / name}.dll")
    for name in ("Foundation", "Media", "Storage", "ApplicationModel", "System"):
        refs.append(f"/r:{wm / ('Windows.' + name + '.winmd')}")
    refs.extend(f"/r:{OUT / name}" for name in DLLS)
    files = [str(f) for f in sorted(SRC.glob("*.cs")) if f.name != "Shortcut.cs"]
    icon = "/win32icon:" + str(SRC / "MistLake.ico")
    subprocess.run(common + refs + ["/target:winexe", icon, "/out:MistLake.exe"] + files, cwd=OUT, check=True)
    shutil.copyfile(SRC / "MistLake.exe.config", OUT / "MistLake.exe.config")
    for name, flags in (("启用雾湖桌面", []), ("恢复原桌面", ["/define:RESTORE"])):
        subprocess.run(common + ["/r:System.Windows.Forms.dll", "/target:winexe", icon, f"/out:{name}.exe"]
                       + flags + [str(SRC / "Shortcut.cs")], cwd=OUT, check=True)
    if test:
        with tempfile.TemporaryDirectory(dir=CACHE) as tmp:
            binary = Path(tmp) / "Checks.exe"
            params = ["/target:exe", "/main:SourceChecks", f"/out:{binary}", str(ROOT / "tests/SourceChecks.cs")]
            subprocess.run(common + refs + params + files, cwd=OUT, check=True)
            subprocess.run([str(binary), str(OUT), str(tmp)], cwd=tmp, check=True)
    if test_windows:
        with tempfile.TemporaryDirectory(dir=CACHE) as tmp:
            binary = Path(tmp) / "MistLakeWindowTest.exe"
            params = ["/target:exe", "/main:WindowFixture", f"/out:{binary}", str(ROOT / "tests/WindowFixture.cs")]
            subprocess.run(common + refs + params + files, cwd=OUT, check=True)
            subprocess.run([str(binary)], cwd=tmp, check=True, timeout=20)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--webview2", type=Path, help="Pinned WebView2 nupkg for offline builds")
    p.add_argument("--test", action="store_true", help="Run isolated native checks. Never starts the desktop.")
    p.add_argument("--test-windows", action="store_true", help="Test only synthetic windows in an interactive session")
    args = p.parse_args()
    if os.name != "nt":
        p.error("Build on 64-bit Windows.")
    CACHE.mkdir(exist_ok=True)
    OUT.mkdir(exist_ok=True)
    os.environ["TMP"] = os.environ["TEMP"] = str(CACHE)
    restore(args.webview2)
    assemble()
    compile_native(args.test, args.test_windows)
    print("Built dist/MistLake.exe")


if __name__ == "__main__":
    main()
