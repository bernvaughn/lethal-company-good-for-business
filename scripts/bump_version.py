"""Raise the version in every place and date the changelog.

Usage: bump_version.py {patch|minor|major|none} [--root DIR] [--date YYYY-MM-DD]

Authors write entries under "## Unreleased" in CHANGELOG.md. This script turns that
heading into "## X.Y.Z - DATE" and adds a new empty "## Unreleased" above it.
With "none" the files keep their version. An undated "## X.Y.Z" heading that
already exists (the first release) takes the Unreleased entries and the date.
Those entries go at the end under a "### Late changes" subheading. An empty
Unreleased adds no subheading.
The last line of stdout is the new version.
"""

import argparse
import datetime
import json
import re
import sys
import tomllib
from pathlib import Path

# (file, pattern with group 1 = text before, group 2 = version, group 3 = text after, template)
PLACES = [
    ("src/PluginInfo.cs", r'(const string Version\s*=\s*")([^"]+)(")', "{v}"),
    ("GoodForBusiness.csproj", r"(<Version>)([^<]+)(</Version>)", "{v}"),
    ("GoodForBusiness.csproj", r"(<FileVersion>)([^<]+)(</FileVersion>)", "{v}"),
    (
        "GoodForBusiness.csproj",
        r"(<AssemblyVersion>)([^<]+)(</AssemblyVersion>)",
        "{v}.0",
    ),
    ("manifest.json", r'("version_number"\s*:\s*")([^"]+)(")', "{v}"),
    ("thunderstore.toml", r'(versionNumber\s*=\s*")([^"]+)(")', "{v}"),
]
SEMVER = re.compile(r"^\d+\.\d+\.\d+$")


class BumpError(Exception):
    pass


def read_versions(root: Path) -> dict:
    out = {}
    m = re.search(PLACES[0][1], (root / "src/PluginInfo.cs").read_text())
    out["PluginInfo.cs"] = m.group(2) if m else None
    m = re.search(PLACES[1][1], (root / "GoodForBusiness.csproj").read_text())
    out["csproj"] = m.group(2) if m else None
    out["manifest.json"] = json.loads((root / "manifest.json").read_text()).get(
        "version_number"
    )
    out["thunderstore.toml"] = tomllib.loads((root / "thunderstore.toml").read_text())[
        "package"
    ].get("versionNumber")
    return out


def next_version(current: str, kind: str) -> str:
    major, minor, patch = (int(x) for x in current.split("."))
    if kind == "major":
        return f"{major + 1}.0.0"
    if kind == "minor":
        return f"{major}.{minor + 1}.0"
    if kind == "patch":
        return f"{major}.{minor}.{patch + 1}"
    return current


def update_changelog(text: str, version: str, date: str, kind: str) -> str:
    lines = text.split("\n")
    heads = [i for i, l in enumerate(lines) if l.startswith("## ")]

    def section(i):
        end = next((h for h in heads if h > i), len(lines))
        return end

    unreleased = next((i for i in heads if lines[i].strip() == "## Unreleased"), None)
    if unreleased is None:
        raise BumpError("CHANGELOG.md has no '## Unreleased' heading")
    if any(re.match(rf"## {re.escape(version)} - ", lines[i]) for i in heads):
        raise BumpError(f"CHANGELOG.md already has a dated heading for {version}")
    u_body = lines[unreleased + 1 : section(unreleased)]
    if not "".join(u_body).strip():
        existing_undated = next(
            (i for i in heads if lines[i].strip() == f"## {version}"), None
        )
        if kind != "none" or existing_undated is None:
            raise BumpError(
                "'## Unreleased' has no text; write the release notes first"
            )
    existing = next((i for i in heads if lines[i].strip() == f"## {version}"), None)
    if kind == "none":
        if existing is None:
            raise BumpError(f"no '## {version}' heading to date; 'none' needs one")
        e_end = section(existing)
        e_body = lines[existing + 1 : e_end]
        while e_body and not e_body[-1].strip():
            e_body.pop()
        merged_tail = list(u_body)
        while merged_tail and not merged_tail[-1].strip():
            merged_tail.pop()
        while merged_tail and not merged_tail[0].strip():
            merged_tail.pop(0)
        new_body = e_body + (
            ["", "### Late changes", ""] + merged_tail if merged_tail else []
        )
        # Rebuild: header, new empty Unreleased, dated section, then the rest without the old Unreleased.
        head = lines[:unreleased]
        rest = [l for k, l in enumerate(lines) if k >= e_end]
        between = lines[section(unreleased) : existing]
        out = (
            head
            + ["## Unreleased", ""]
            + between
            + [f"## {version} - {date}"]
            + new_body
            + [""]
            + rest
        )
        return "\n".join(out)
    if existing is not None:
        raise BumpError(f"CHANGELOG.md already has an undated '## {version}' heading")
    lines[unreleased] = f"## {version} - {date}"
    lines[unreleased:unreleased] = ["## Unreleased", ""]
    return "\n".join(lines)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("kind", choices=["patch", "minor", "major", "none"])
    ap.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent)
    ap.add_argument("--date", default=datetime.date.today().isoformat())
    a = ap.parse_args(argv)
    root = a.root
    try:
        versions = read_versions(root)
        if len(set(versions.values())) != 1 or None in versions.values():
            raise BumpError(f"versions differ: {versions}")
        current = versions["thunderstore.toml"]
        if not SEMVER.match(current):
            raise BumpError(f"version {current!r} is not X.Y.Z")
        new = next_version(current, a.kind)
        changelog = root / "CHANGELOG.md"
        new_log = update_changelog(changelog.read_text(), new, a.date, a.kind)
        writes = {}
        if a.kind != "none":
            for name, pattern, tmpl in PLACES:
                path = root / name
                text = writes.get(path, path.read_text())
                found = re.findall(pattern, text)
                if len(found) != 1:
                    raise BumpError(
                        f"{name}: pattern {pattern} matched {len(found)} times"
                    )
                value = tmpl.format(v=new)
                writes[path] = re.sub(
                    pattern,
                    lambda m, value=value: m.group(1) + value + m.group(3),
                    text,
                )
        writes[changelog] = new_log
        for path, text in writes.items():
            path.write_text(text)
    except BumpError as e:
        print(f"FAIL: {e}", file=sys.stderr)
        return 1
    print(new)
    return 0


if __name__ == "__main__":
    sys.exit(main())
