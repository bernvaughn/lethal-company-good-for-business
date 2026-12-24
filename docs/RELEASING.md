# Releasing

These steps are for the owner. You do them once, then tag each release.

## One-time setup

1. Make a Thunderstore account at https://thunderstore.io. Sign in with GitHub or Discord.
2. Make a team. The team name is the package namespace. It must be `bernvaughn`, the `namespace` in `thunderstore.toml`. If that name is taken, change `namespace` in `thunderstore.toml` and the zip name in the checks.
3. Open the team settings, then Service Accounts. Create one and copy the token. Thunderstore shows it only once.
4. Open the GitHub repository: Settings, Secrets and variables, Actions, New repository secret. Name it `TCLI_AUTH_TOKEN`. Paste the token.

## Each release

1. Bump the version in `src/PluginInfo.cs`, `GoodForBusiness.csproj`, `manifest.json` and `thunderstore.toml`.
2. In `CHANGELOG.md`, move the `Unreleased` notes under the new version.
3. Merge to `main`.
4. Run `git tag v0.1.0 && git push origin v0.1.0`. Use your own version number.
5. Check the Actions run, the GitHub release and the Thunderstore page.

The workflow builds the package, makes a GitHub release with the zip, then runs `tcli publish`. If `TCLI_AUTH_TOKEN` is not set, the publish step logs a notice and is skipped. The release still succeeds.

## Dry run

Push a tag such as `v0.1.0-rc.1`. The base must match the package version. It makes a GitHub pre-release and skips the Thunderstore publish. Delete the tag and the release afterwards.

## If publish fails

Thunderstore accepts a version number only once. Bump the version and tag again.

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
