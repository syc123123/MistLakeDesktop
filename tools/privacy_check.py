"""Check the exact Git index, or an existing revision, without displaying matching private text."""
from pathlib import Path, PurePosixPath
from collections import Counter
import argparse
import hashlib
import os
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
NAME = "MistLake Desktop"
EMAIL = "mistlake@users.invalid"
FILE = re.compile(
    r"(?:\.gitignore|\.gitattributes|README\.md|build\.py|hooks/pre-commit|"
    r"src/(?:[a-zA-Z0-9_-]+\.cs|MistLake\.exe\.config|MistLake\.ico)|"
    r"ui/(?:[a-zA-Z0-9_-]+\.(?:js|css)|index\.html)|"
    r"tests/[a-zA-Z_0-9-]+\.(?:cs|py)|tools/[a-zA-Z_0-9-]+\.py|"
    r"assets/(?:checksums\.sha256|preview/(?:main|side|picker|library)\.jpg|"
    r"(?:hd|thumb)/(?:0[1-7]|1[1-5])-(?:main|side)\.(?:png|jpg)))"
)
SCAN = {
    "local path": r"(?i)(?:[a-z]:[\\/]+(?:users|software|windows|documents|program files|desktop|work|projects)[\\/]|/(?:home|Users)/[^/\s]{2,}/|file:/{2,3}[a-z]:)",
    "Windows profile": r"(?i)\\(?:users|documents and settings)\\[^\\\s]+|S-1-5-21-(?:\d+-){2,}\d+",
    "mail address": r"(?i)(?<![\w.+-])[a-z0-9_][a-z0-9_.+%-]*@[a-z0-9.-]+\.[a-z]{2,}",
    "phone number": r"(?<!\d)(?:\+?86[ -]?)?1[3-9]\d{9}(?!\d)",
    "access token": r"(?i)(?:gh[pousr]_[a-z0-9]{22,}|github_pat_[a-z0-9_]{24,}|sk-[a-z0-9_-]{24,}|AKIA[A-Z0-9]{16}|xox[bpa]-[\w-]{12,})",
    "secret assignment": r"""(?ix)(?:api[_-]?key|password|passwd|access[_-]?token|client[_-]?secret|private[_-]?key)\s*["']?\s*[:=]\s*["'][^"'\s]{6,}""",
    "authorization": r"(?i)(?:authorization:\s*(?:bearer|basic)\s+\S{12,}|https?://[^/\s]+:[^/\s]+@)",
    "private key": r"-{5}BEGIN (?:RSA |EC |OPENSSH |DSA )?PRIVATE KEY-{5}",
    "embedded media or opaque block": r"(?:[A-Za-z0-9+/]{450,}|data:image/[^;\s]+;base64,[\w+/=]{48,})",
    "fixed coordinates": r"(?i)(?:\b(?:latitude|longitude)[=:]\s*[+-]?\d{1,3}\.\d{3,}|[+-]?\d{1,2}\.\d{4,}\s*,\s*[+-]?\d{1,3}\.\d{4,})",
    "private network address": r"\b(?:10|192\.168|172\.(?:1[6-9]|2\d|3[01]))(?:\.\d{1,3}){2,3}\b",
}


def git(*args, optional=False):
    p = subprocess.run(["git", *args], cwd=ROOT, stdout=subprocess.PIPE,
                       stderr=subprocess.DEVNULL, check=False)
    if p.returncode and not optional:
        raise SystemExit("Cannot read repository metadata.")
    return p.stdout


def write_problem(path, reason):
    issues.append(f"{path}: {reason}")


def check_identity(rev):
    if not rev:
        for role in ("AUTHOR", "COMMITTER"):
            ident = git("var", "GIT_" + role + "_IDENT").decode("utf-8", "replace")
            if not ident.startswith(f"{NAME} <{EMAIL}> "):
                write_problem("index", "configure the documented local project identity before committing")
    else:
        people = git("show", "-s", "--format=%an%x00%ae%x00%cn%x00%ce", rev).decode().strip().split("\0")
        if people != [NAME, EMAIL, NAME, EMAIL]:
            write_problem("revision", "non-project author or committer")


def read_entries(rev):
    entries = git("ls-tree", "-r", "-z", rev) if rev else git("ls-files", "--stage", "-z")
    by_path = {}
    for entry in entries.split(b"\0"):
        if not entry:
            continue
        fields, rawname = entry.split(b"\t", 1)
        name = rawname.decode("utf-8", "replace")
        mode, second, third = fields.decode().split()
        if not FILE.fullmatch(name) or mode not in ("100644", "100755") or (not rev and third != "0"):
            write_problem("index", "unexpected file, mode or unresolved merge (inspect git status)")
            continue
        by_path[name] = third if rev else second
    return by_path


def personal_markers():
    possible = [os.environ.get("USERNAME"), os.environ.get("COMPUTERNAME")]
    url = git("remote", "get-url", "origin", optional=True).decode("utf-8", "replace")
    m = re.search(r"github\.com[:/]([^/]+)/", url, re.I)
    if m:
        possible.append(m[1])
    return {s.casefold() for s in possible if s and len(s) >= 5 and s.lower() not in ("admin", "administrator", "runner", "desktop")}


def check_content(path, data, markers):
    if len(data) > 400000 or b"\x00" in data:
        write_problem(path, "oversize or binary text file")
        return
    try:
        s = data.decode("utf-8-sig").replace(EMAIL, "[project identity]")
    except UnicodeError:
        write_problem(path, "unexpected text encoding")
        return
    if any(m in s.casefold() for m in markers):
        write_problem(path, "local account, machine name or repository owner in text")
    for kind, pattern in SCAN.items():
        match = re.search(pattern, s)
        if match:
            line = s.count("\n", 0, match.start()) + 1
            write_problem(f"{path}:{line}", kind)


def check(rev):
    check_identity(rev)
    items = read_entries(rev)
    markers = personal_markers()
    digest_file = "assets/checksums.sha256"
    approved = {}
    if digest_file in items:
        for line in git("cat-file", "blob", items[digest_file]).decode("ascii").splitlines():
            if not re.fullmatch(r"[a-f0-9]{64}  [A-Za-z0-9_./-]+", line):
                write_problem(digest_file, "invalid image inventory")
                continue
            digest, path = line.split("  ")
            approved[path] = digest
    # Read the exact staged objects. Never substitute a possibly different working copy.
    batch = subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT,
                             stdin=subprocess.PIPE, stdout=subprocess.PIPE)
    total = 0
    counts = Counter()
    try:
        for path, oid in sorted(items.items()):
            batch.stdin.write((oid + "\n").encode("ascii"))
            batch.stdin.flush()
            object_id, kind, size = batch.stdout.readline().split()
            if kind != b"blob" or int(size) > 20000000:
                raise SystemExit("Unexpected object type or excessive file size.")
            data = batch.stdout.read(int(size))
            if len(data) != int(size) or batch.stdout.read(1) != b"\n":
                raise SystemExit("Incomplete Git object read.")
            total += len(data)
            suffix = PurePosixPath(path).suffix
            counts["preview" if path.startswith("assets/preview/") else suffix] += 1
            if suffix in (".png", ".jpg", ".ico"):
                if hashlib.sha256(data).hexdigest() != approved.get(path):
                    write_problem(path, "image needs review and a matching inventory entry")
                if suffix == ".png":
                    i = 8
                    ok = data[:8] == b"\x89PNG\r\n\x1a\n"
                    while i < len(data):
                        size = int.from_bytes(data[i:i+4], "big")
                        ok &= data[i+4:i+8] in (b"IHDR", b"pHYs", b"IDAT", b"IEND")
                        i += 12 + size
                    if not ok or i != len(data):
                        write_problem(path, "unexpected PNG metadata")
                elif suffix == ".jpg" and any(x in data for x in (b"Exif\x00", b"Photoshop 3.0", b"http://ns.adobe.com/xap")):
                    write_problem(path, "EXIF, IPTC or XMP in JPEG")
            else:
                check_content(path, data, markers)
    finally:
        batch.stdin.close()
        batch.stdout.close()
        batch.wait()
    if issues:
        for message in issues:
            print(message, file=sys.stderr)
        raise SystemExit("Privacy review required. No matching values were printed.")
    print(f"Privacy check OK: {len(items)} files ({counts['.png']} UHD, "
          f"{counts['.jpg']} thumbnails, {counts['preview']} previews), {total} bytes.")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    group = p.add_mutually_exclusive_group(required=True)
    group.add_argument("--staged", action="store_true")
    group.add_argument("--revision", help="Commit ID, branch name or tag")
    opts = p.parse_args()
    issues = []
    if opts.revision:
        opts.revision = git("rev-parse", "--verify", "--end-of-options", opts.revision + "^{commit}").decode().strip()
    check(opts.revision)
