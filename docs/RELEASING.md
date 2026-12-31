# Releasing

These steps are for the owner. You do them once, then tag each release.

## One-time setup

1. Make a Thunderstore account and the team `bernvaughn` (the `namespace` in `thunderstore.toml`).
2. In the team settings, create a Service Account and copy its token.
3. In the GitHub repository add the secret `THUNDERSTORE_TOKEN` with that token.
4. Make the GitHub environment `thunderstore` with you as required reviewer.

## Each release

1. Write notes under `## Unreleased` in `CHANGELOG.md` in each pull request.
2. Open Actions, pick Release, click Run workflow on `main`, and pick the bump (`patch`, `minor`, `major`). Use `none` only for the first release: it releases the version in the files. Unreleased lines go under `### Late changes` at the end of that section.
3. Approve the `thunderstore` deployment when the run asks.
4. Check the GitHub release and the Thunderstore page.

The run bumps and checks everything first. Then it pushes the commit and tag together, makes the GitHub release, and publishes the same zip. CI runs a release rehearsal on every push and pull request. It bumps `patch` and `minor` on a scratch checkout and runs every release check except the push. A missing `THUNDERSTORE_TOKEN` fails the publish job with a clear message.

## If publish fails

Thunderstore accepts a version number only once and cannot replace it. The commit, tag and GitHub release stay. "Re-run failed jobs" uses the old workflow file. A new normal run stops at "Fail if the tag exists".

To recover, fix the cause. Then open Actions > Release > Run workflow on `main`. Set `publish_only_tag` to the tag, for example `v0.1.0`. The bump is ignored. The run takes the zip from that tag's GitHub release, checks it, and waits for you to approve the `thunderstore` environment. A version already on Thunderstore is skipped, so a repeat run is safe.

## For developers

### Build

```bash
dotnet build GoodForBusiness.csproj --configuration Release
```

### Project structure

```
src/          - Mod source code
Tests/        - Unit tests
.github/      - CI/CD workflows
```

Thunderstore package files live at the repository root: `manifest.json`, `icon.png` (256x256), `README.md`, `CHANGELOG.md` and `thunderstore.toml`.

### Packages

Every CI run builds the Thunderstore package with `tcli` and uploads it as an artifact. Download it and import it in r2modman with "Import local mod".

## More points

- Before 1.0.0, set the `DebugLogging` default back to `false`. Also update the row in docs/SETTINGS.md and the test that pins it.
- The run refuses any branch but `main`. Two releases cannot run at once.
- The package is checked before any push, so a bad package never leaves a commit or a tag.
- Do not push a tag by hand. A tag does not start a release.
- Check the GitHub release before you approve. A Thunderstore version cannot be replaced or deleted.
- `scripts/bump_version.py` raises the version in `src/PluginInfo.cs`, `GoodForBusiness.csproj`, `manifest.json` and `thunderstore.toml`. It turns `## Unreleased` into `## X.Y.Z - date`.
