import re
import unittest
from pathlib import Path

WF = Path(__file__).resolve().parents[2] / ".github" / "workflows"


def publish_job() -> str:
    text = (WF / "release.yml").read_text()
    m = re.search(
        r"^  publish-thunderstore:\n(.*?)(?=^  \S|\Z)", text, re.DOTALL | re.MULTILINE
    )
    assert m, "publish-thunderstore job not found"
    return m.group(1)


class ReleaseWorkflowTests(unittest.TestCase):
    def test_checkout_comes_before_the_artifact_download(self):
        job = publish_job()
        co = [m.start() for m in re.finditer(r"uses: actions/checkout@", job)]
        dl = [m.start() for m in re.finditer(r"uses: actions/download-artifact@", job)]
        self.assertTrue(co and dl)
        self.assertLess(max(co), min(dl))

    def test_the_zip_is_checked_before_publish(self):
        job = publish_job()
        self.assertIn("test -f", job)
        self.assertLess(job.index("test -f"), job.index("tcli publish"))
        self.assertLess(job.index("actions/download-artifact@"), job.index("test -f"))

    def test_no_node20_action_majors(self):
        for name in ("release.yml", "ci.yml"):
            text = (WF / name).read_text()
            for bad in (
                "setup-dotnet@v4",
                "upload-artifact@v4",
                "download-artifact@v4",
                "action-gh-release@v2",
            ):
                self.assertNotIn(bad, text, f"{name} uses {bad}")


if __name__ == "__main__":
    unittest.main()
