import re
import unittest
from pathlib import Path

WF = Path(__file__).resolve().parents[2] / ".github" / "workflows"


def job(file: str, name: str) -> str:
    text = (WF / file).read_text()
    m = re.search(
        rf"^  {re.escape(name)}:\n(.*?)(?=^  \S|\Z)", text, re.DOTALL | re.MULTILINE
    )
    assert m, f"{name} job not found in {file}"
    return m.group(1)


def publish_job() -> str:
    return job("release.yml", "publish-thunderstore")


def steps(body: str) -> list[tuple[str, str]]:
    """Return (name, block) for each step, in order."""
    parts = re.split(r"^      - (?=name:|uses:)", body, flags=re.MULTILINE)[1:]
    out = []
    for p in parts:
        # Drop the comment lines that lead the next step.
        p = re.sub(r"(\n\s*(#.*)?)+\Z", "\n", p)
        m = re.match(r"name: (.*)", p)
        out.append((m.group(1).strip() if m else p.splitlines()[0], p))
    return out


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

    def test_prepare_tests_after_bump_before_push(self):
        names = [n for n, _ in steps(job("release.yml", "prepare"))]
        bump = names.index("Bump the version")
        push = names.index("Commit the bump, tag and push")
        for t in ("Test", "Python unit tests"):
            self.assertLess(bump, names.index(t), t)
            self.assertLess(names.index(t), push, t)

    def test_rehearsal_mirrors_prepare(self):
        prep = steps(job("release.yml", "prepare"))
        names = [n for n, _ in prep]
        lo = names.index("Bump the version")
        hi = names.index("Commit the bump, tag and push")
        expect = [(n, b) for n, b in prep[lo:hi] if n != "Fail if the tag exists"]
        reh_body = job("ci.yml", "release-rehearsal")
        reh = dict(steps(reh_body))
        reh_names = [n for n, _ in steps(reh_body)]
        pos = -1
        for n, b in expect:
            self.assertIn(n, reh, f"rehearsal lacks step {n}")
            run_p = re.search(r"run: .*", b, re.DOTALL)
            run_r = re.search(r"run: .*", reh[n], re.DOTALL)
            if n == "Bump the version":
                run_p = run_r = None
            if run_p and run_r:
                self.assertEqual(
                    run_p.group(0).strip(), run_r.group(0).strip(), f"{n} differs"
                )
            self.assertGreater(reh_names.index(n), pos, f"{n} out of order")
            pos = reh_names.index(n)
        self.assertRegex(reh_body, r"bump:\s*\[patch, minor\]")
        self.assertNotIn("git push", reh_body)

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
