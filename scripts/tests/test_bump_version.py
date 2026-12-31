import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
FILES = [
    "src/PluginInfo.cs",
    "GoodForBusiness.csproj",
    "manifest.json",
    "thunderstore.toml",
    "CHANGELOG.md",
]
VERSION_FILES = FILES[:4]

FIXTURES = {
    "src/PluginInfo.cs": (
        "namespace GoodForBusiness\n{\n    public static class PluginInfo\n    {\n"
        '        public const string Version = "0.1.0";\n    }\n}\n'
    ),
    "GoodForBusiness.csproj": (
        "<Project>\n  <PropertyGroup>\n"
        "    <Version>0.1.0</Version>\n"
        "    <FileVersion>0.1.0</FileVersion>\n"
        "    <AssemblyVersion>0.1.0.0</AssemblyVersion>\n"
        "  </PropertyGroup>\n</Project>\n"
    ),
    "manifest.json": (
        '{\n  "name": "GoodForBusiness",\n  "version_number": "0.1.0",\n'
        '  "dependencies": [\n    "BepInEx-BepInExPack-5.4.2100"\n  ]\n}\n'
    ),
    "thunderstore.toml": (
        '[package]\nnamespace = "bernvaughn"\nname = "GoodForBusiness"\n'
        'versionNumber = "0.1.0"\n\n[package.dependencies]\n'
        'BepInEx-BepInExPack = "5.4.2100"\n'
    ),
    "CHANGELOG.md": (
        "# Changelog\n\n## Unreleased\n\n- New thing.\n\n## 0.1.0\n\nFirst build.\n"
    ),
}


def run(script, *args):
    return subprocess.run(
        [sys.executable, "-I", str(REPO / "scripts" / script), *args],
        capture_output=True,
        check=False,
        text=True,
    )


class BumpTests(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp, True)
        # Fixed fixtures at 0.1.0. The tests never read the live repo files.
        for f, text in FIXTURES.items():
            (self.tmp / f).parent.mkdir(parents=True, exist_ok=True)
            (self.tmp / f).write_text(text)
        self.before = {f: (self.tmp / f).read_text() for f in FILES}

    def bump(self, kind):
        return run(
            "bump_version.py", kind, "--root", str(self.tmp), "--date", "2030-01-02"
        )

    def version(self):
        m = re.search(
            r"versionNumber\s*=\s*\"([^\"]+)\"",
            (self.tmp / "thunderstore.toml").read_text(),
        )
        return m.group(1)

    def check_all(self, version):
        self.assertIn(
            f'Version = "{version}"', (self.tmp / "src/PluginInfo.cs").read_text()
        )
        csproj = (self.tmp / "GoodForBusiness.csproj").read_text()
        self.assertIn(f"<Version>{version}</Version>", csproj)
        self.assertIn(f"<FileVersion>{version}</FileVersion>", csproj)
        self.assertIn(f"<AssemblyVersion>{version}.0</AssemblyVersion>", csproj)
        self.assertIn(
            f'"version_number": "{version}"', (self.tmp / "manifest.json").read_text()
        )
        self.assertEqual(self.version(), version)

    def test_bumps(self):
        for kind, expect in [
            ("patch", "0.1.1"),
            ("minor", "0.2.0"),
            ("major", "1.0.0"),
        ]:
            with self.subTest(kind=kind):
                for f, t in self.before.items():
                    (self.tmp / f).write_text(t)
                r = self.bump(kind)
                self.assertEqual(r.returncode, 0, r.stderr)
                self.assertEqual(r.stdout.strip().splitlines()[-1], expect)
                self.check_all(expect)
                for f in VERSION_FILES:
                    self.assertNotEqual((self.tmp / f).read_text(), self.before[f], f)
                log = (self.tmp / "CHANGELOG.md").read_text()
                self.assertEqual(log.count(f"## {expect} - 2030-01-02"), 1)
                self.assertEqual(log.count("## Unreleased"), 1)
                self.assertLess(log.index("## Unreleased"), log.index(f"## {expect}"))
                self.assertLess(log.index(f"## {expect}"), log.index("- New thing."))

    def test_none_dates_existing_heading(self):
        r = self.bump("none")
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertEqual(r.stdout.strip(), "0.1.0")
        self.check_all("0.1.0")
        for f in VERSION_FILES:
            self.assertEqual((self.tmp / f).read_text(), self.before[f], f)
        log = (self.tmp / "CHANGELOG.md").read_text()
        self.assertEqual(log.count("## 0.1.0"), 1)
        self.assertIn("## 0.1.0 - 2030-01-02", log)
        self.assertEqual(log.count("## Unreleased"), 1)
        self.assertLess(log.index("First build."), log.index("- New thing."))
        self.assertLess(log.index("## Unreleased"), log.index("## 0.1.0"))

    def test_none_puts_folded_lines_under_late_changes(self):
        (self.tmp / "CHANGELOG.md").write_text(
            "# Changelog\n\n## Unreleased\n\n- Late one.\n- Late two.\n\n"
            "## 0.1.0\n\nFirst build.\n\n### Multiplayer\n\nNeeds the mod.\n"
        )
        r = self.bump("none")
        self.assertEqual(r.returncode, 0, r.stderr)
        log = (self.tmp / "CHANGELOG.md").read_text()
        self.assertEqual(log.count("### Late changes"), 1)
        i = log.index("### Late changes")
        self.assertLess(log.index("Needs the mod."), i)
        self.assertLess(i, log.index("- Late one."))
        self.assertLess(log.index("- Late one."), log.index("- Late two."))
        section = log[log.index("## 0.1.0 - ") :]
        self.assertEqual(
            re.findall(r"^### .*", section, re.MULTILINE)[-1], "### Late changes"
        )

    def test_none_with_empty_unreleased_adds_no_late_changes(self):
        (self.tmp / "CHANGELOG.md").write_text(
            "# Changelog\n\n## Unreleased\n\n## 0.1.0\n\nFirst build.\n"
        )
        r = self.bump("none")
        self.assertEqual(r.returncode, 0, r.stderr)
        log = (self.tmp / "CHANGELOG.md").read_text()
        self.assertNotIn("Late changes", log)
        self.assertIn("## 0.1.0 - 2030-01-02", log)

    def test_empty_unreleased_fails(self):
        (self.tmp / "CHANGELOG.md").write_text(
            "# Changelog\n\n## Unreleased\n\n## 0.1.0\n\nFirst build.\n"
        )
        r = self.bump("patch")
        self.assertEqual(r.returncode, 1)
        self.assertEqual(self.version(), "0.1.0")

    def test_disagreeing_versions_fail(self):
        p = self.tmp / "manifest.json"
        p.write_text(p.read_text().replace("0.1.0", "0.0.9"))
        self.assertEqual(self.bump("patch").returncode, 1)

    def test_dated_heading_exists_fails(self):
        (self.tmp / "CHANGELOG.md").write_text(
            "# C\n\n## Unreleased\n\n- x\n\n## 0.1.1 - 2020-01-01\n\n- y\n"
        )
        self.assertEqual(self.bump("patch").returncode, 1)


class WorkflowTests(unittest.TestCase):
    def test_no_version_in_zip_names(self):
        for wf in (REPO / ".github/workflows").glob("*.yml"):
            for n, line in enumerate(wf.read_text().splitlines(), 1):
                self.assertIsNone(
                    re.search(r"\d+\.\d+\.\d+[^\s]*\.zip", line), f"{wf.name}:{n}"
                )


if __name__ == "__main__":
    unittest.main()
