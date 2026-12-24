"""Check that the four version places and the dependency lists agree.

Usage: check_versions.py [--tag vX.Y.Z[-suffix]] [--print-version]

--print-version prints only the version on success, for use in workflows.
"""

import json
import re
import sys
import tomllib
from pathlib import Path

root = Path(__file__).resolve().parent.parent


def main() -> int:
    versions = {}
    m = re.search(r'Version\s*=\s*"([^"]+)"', (root / "src/PluginInfo.cs").read_text())
    versions["PluginInfo.cs"] = m.group(1) if m else None
    m = re.search(
        r"<Version>([^<]+)</Version>", (root / "GoodForBusiness.csproj").read_text()
    )
    versions["csproj"] = m.group(1) if m else None
    manifest = json.loads((root / "manifest.json").read_text())
    versions["manifest.json"] = manifest.get("version_number")
    toml = tomllib.loads((root / "thunderstore.toml").read_text())
    pkg = toml["package"]
    versions["thunderstore.toml"] = pkg.get("versionNumber")

    errors = []
    if len(set(versions.values())) != 1 or None in versions.values():
        errors.append(f"versions differ: {versions}")

    deps = sorted(f"{k}-{v}" for k, v in pkg.get("dependencies", {}).items())
    if deps != sorted(manifest.get("dependencies", [])):
        errors.append(
            f"dependencies differ: toml={deps} manifest={manifest.get('dependencies')}"
        )

    if "--tag" in sys.argv:
        tag = sys.argv[sys.argv.index("--tag") + 1]
        # vX.Y.Z or a pre-release tag such as vX.Y.Z-rc.1. The base must match.
        if tag.split("-", 1)[0] != f"v{versions['thunderstore.toml']}":
            errors.append(
                f"tag {tag} does not match version {versions['thunderstore.toml']}"
            )

    for e in errors:
        print(
            "FAIL:", e, file=sys.stderr if "--print-version" in sys.argv else sys.stdout
        )
    if not errors and "--print-version" in sys.argv:
        print(versions["thunderstore.toml"])
    elif not errors:
        print(f"OK: version {versions['thunderstore.toml']}")
    return 1 if errors else 0


sys.exit(main())
