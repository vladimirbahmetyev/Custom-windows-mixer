# Contributing

## Build

```powershell
winget install Microsoft.DotNet.SDK.8 JRSoftware.InnoSetup
dotnet build SoundControl -c Release -warnaserror   # run SoundControl\bin\Release\net8.0-windows\SoundControl.exe
.\build-windows.ps1                                 # installer → dist\SoundControl-Setup.exe
```

A copy run from `bin\` does not update itself: only an installed copy (with `unins000.exe`
next to the exe) does. `SOUNDCONTROL_UPDATE_URL` points the updater at another `latest.json`
for testing.

README screenshots are rendered by the app itself from demo data (made-up devices, common
apps; icons come from the apps installed on your machine), in English:

```powershell
dotnet build SoundControl -c Release
SoundControl\bin\Release\net8.0-windows\SoundControl.exe --screenshots docs
```

Regenerate them in the same commit as a visible UI change.

The icon is generated: `powershell -File installer\make-icon.ps1` writes `SoundControl\app.ico`
and `installer\icon-256.png`.

## Test

CI ([tests.yml](.github/workflows/tests.yml)) builds the app with warnings as errors on every
code push. There are no automated UI tests: check the mixer, the device switcher and the tray
menu by hand after a change.

## Release

Bump `<Version>` in [SoundControl/SoundControl.csproj](SoundControl/SoundControl.csproj) and
push to `main`. [release.yml](.github/workflows/release.yml) runs the build check, builds the
installer on `windows-latest`, then [publish.py](installer/publish.py) commits it to
[releases/](releases/) with `releases/latest.json` (the update feed) and the version in the
README Download table. A newer version cancels the build of an older one. Re-run manually via
Actions → Release → Run workflow (**force** rebuilds the current version).

### Signing

Installers are signed through [SignPath Foundation](https://signpath.org) (see the
[code signing policy](README.md#code-signing-policy)). The `sign` job in release.yml runs only
when the repository variable `SIGNPATH_ORGANIZATION_ID` and the secret `SIGNPATH_API_TOKEN`
are set; optional variables `SIGNPATH_PROJECT_SLUG` (default `Custom-windows-mixer`) and
`SIGNPATH_SIGNING_POLICY_SLUG` (default `release-signing`). The artifact configuration for
the SignPath project is in [.signpath/artifact-configuration.xml](.signpath/artifact-configuration.xml).

Every signing request needs manual approval in SignPath: approve it there after pushing a
version bump. The job waits up to ~5.5 hours, then the release is not published; re-run
the workflow to try again. Without the variable, releases go out unsigned.

Installed copies check `latest.json` once a day and install the update silently; **Check for
updates** in the tray menu does it at once.

## Commits

See [CLAUDE.md](CLAUDE.md#commits).
