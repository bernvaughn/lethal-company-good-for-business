"""Check a Thunderstore package zip: file list, manifest rules, icon, patched DLL.

Usage: check_package.py [--no-build-compare] [--version X.Y.Z] <zip>
"""

import json
import re
import struct
import sys
import zipfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
MAX_TEXT = 100_000
EXPECTED = {
    "manifest.json",
    "icon.png",
    "README.md",
    "CHANGELOG.md",
    "BepInEx/plugins/GoodForBusiness/GoodForBusiness.dll",
}


def check(z, want_version=None, compare=True) -> list[str]:
    names = {n for n in z.namelist() if not n.endswith("/")}
    errors = []
    if names != EXPECTED:
        errors.append(
            f"entries differ: extra={sorted(names - EXPECTED)} missing={sorted(EXPECTED - names)}"
        )

    if "manifest.json" in names:
        m = json.loads(z.read("manifest.json").decode("utf-8-sig"))
        if not re.fullmatch(r"[A-Za-z0-9_]+", m.get("name", "")):
            errors.append("bad manifest name")
        if not re.fullmatch(r"\d+\.\d+\.\d+", m.get("version_number", "")):
            errors.append("bad version_number")
        if want_version is not None and m.get("version_number") != want_version:
            errors.append(
                f"manifest version_number {m.get('version_number')} is not {want_version}"
            )
        n = len(m.get("description", ""))
        if n > 250:
            errors.append(
                f"description is {n} characters, Thunderstore allows at most 250"
            )
        if not m.get("website_url", "") and "website_url" not in m:
            errors.append("website_url missing")
        for d in m.get("dependencies", []):
            if not re.fullmatch(r"[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+", d):
                errors.append(f"bad dependency string {d}")

    if "icon.png" in names:
        h = z.read("icon.png")[:24]
        if h[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", h[16:24]) != (
            256,
            256,
        ):
            errors.append("icon.png is not a 256x256 PNG")

    for doc in ("README.md", "CHANGELOG.md"):
        if doc in names:
            try:
                n = len(z.read(doc).decode("utf-8-sig"))
            except UnicodeDecodeError:
                errors.append(f"{doc} is not valid UTF-8")
                continue
            if n > MAX_TEXT:
                errors.append(
                    f"{doc} is {n} characters, Thunderstore allows at most {MAX_TEXT}"
                )

    dll = "BepInEx/plugins/GoodForBusiness/GoodForBusiness.dll"
    built = root / "bin/Release/netstandard2.1/GoodForBusiness.dll"
    if dll in names and compare:
        if not built.exists():
            errors.append(f"{built} not found to compare")
        elif z.read(dll) != built.read_bytes():
            errors.append("packaged DLL differs from the patched Release build")

    return errors


def main() -> int:
    args = sys.argv[1:]
    compare = True
    want_version = None
    paths = []
    while args:
        a = args.pop(0)
        if a == "--no-build-compare":
            compare = False
        elif a == "--version":
            want_version = args.pop(0) if args else None
        else:
            paths.append(a)
    if len(paths) != 1 or (want_version is None and "--version" in sys.argv):
        print(__doc__)
        return 2
    z = zipfile.ZipFile(paths[0])
    errors = check(z, want_version, compare)
    for e in errors:
        print("FAIL:", e)
    if not errors:
        print("OK: package checks passed")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
