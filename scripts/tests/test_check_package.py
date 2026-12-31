import importlib.util
import io
import json
import struct
import unittest
import zipfile
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
_spec = importlib.util.spec_from_file_location(
    "check_package", ROOT / "scripts" / "check_package.py"
)
cp = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(cp)


def png(w, h):
    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d))

    raw = b"".join(b"\x00" + b"\x00" * w for _ in range(h))
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 0, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(raw))
        + chunk(b"IEND", b"")
    )


def build(readme="hi", changelog="hi", description="d", icon=None):
    manifest = {
        "name": "GoodForBusiness",
        "version_number": "0.1.0",
        "description": description,
        "website_url": "https://example.com",
        "dependencies": [],
    }
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        z.writestr("manifest.json", json.dumps(manifest))
        z.writestr("icon.png", png(256, 256) if icon is None else icon)
        z.writestr("README.md", readme.encode("utf-8"))
        z.writestr("CHANGELOG.md", changelog.encode("utf-8"))
        z.writestr("BepInEx/plugins/GoodForBusiness/GoodForBusiness.dll", b"x")
    return zipfile.ZipFile(buf)


def run(**kw):
    return cp.check(build(**kw), compare=False)


class CheckPackageTests(unittest.TestCase):
    def test_good_package(self):
        self.assertEqual(run(), [])

    def test_readme_limit(self):
        self.assertEqual(run(readme="a" * 100_000), [])
        errs = run(readme="a" * 100_001)
        self.assertEqual(len(errs), 1)
        self.assertIn("README.md", errs[0])

    def test_changelog_limit(self):
        self.assertEqual(run(changelog="a" * 100_000), [])
        errs = run(changelog="a" * 100_001)
        self.assertEqual(len(errs), 1)
        self.assertIn("CHANGELOG.md", errs[0])

    def test_counts_characters_not_bytes(self):
        self.assertEqual(run(readme="é" * 100_000), [])

    def test_description_limit(self):
        self.assertEqual(run(description="a" * 250), [])
        self.assertTrue(run(description="a" * 251))

    def test_icon(self):
        self.assertEqual(run(icon=png(256, 256)), [])
        self.assertTrue(run(icon=png(128, 128)))
        self.assertTrue(run(icon=b"not a png at all, just text bytes"))

    def test_bad_utf8_is_an_error(self):
        z = build()
        buf = io.BytesIO()
        with zipfile.ZipFile(buf, "w") as w:
            for n in z.namelist():
                w.writestr(n, b"\xff\xfe\xfa" if n == "README.md" else z.read(n))
        errs = cp.check(zipfile.ZipFile(buf), compare=False)
        self.assertTrue(any("README.md" in e for e in errs))

    def test_repo_text_under_limit(self):
        for name in ("README.md", "CHANGELOG.md"):
            text = (ROOT / name).read_text(encoding="utf-8-sig")
            self.assertLessEqual(len(text), cp.MAX_TEXT, name)


if __name__ == "__main__":
    unittest.main()
