# SoundControl

Tray volume mixer for Windows (C#, .NET 8, WPF, NAudio). Release pipeline mirrors
[srpski-titlovi](https://github.com/vladimirbahmetyev/srpski-titlovi).

## Commits

English only, subject and body.

**Subject:** `<scope>: <summary>`, at most 72 characters, no trailing period.

- `<scope>` is the version for a commit that bumps it (`0.4.0: ...`), otherwise the area:
  `mixer`, `tray`, `settings`, `audio`, `updater`, `installer`, `build-windows`,
  `release`, `ci`, `docs`, `skills`.
- `<summary>` is imperative and lowercase: `keep the slider while dragging to 100%`,
  not `Fixed ...` / `fixes ...`. Name the user-visible effect, not the file you touched.

**Body** (skip it for trivial changes): a blank line after the subject, wrapped at 72.

- Lead with why: the problem or symptom, then what changed. Not a file list; the diff shows that.
- Several changes: a `- ` bullet each.
- Back claims with numbers when you have them (`2.2 MB installer`, `500 ms poll`).
- Trailers (`Co-Authored-By: ...`) go last, after a blank line.

**Scope of a commit:** one logical change. A version bump ships in the same commit as the
change it releases; the version lives only in `<Version>` of `SoundControl/SoundControl.csproj`.

**Automated commits** keep a fixed subject so they are easy to filter:
`Installer X.Y.Z (Windows)` from `installer/publish.py` (run by `.github/workflows/release.yml`).

Example:

```
0.2.0: show only the current output device, add a device switcher

The mixer listed every checked device at once, which got long with
several outputs. Now it shows the Windows default device only.

- checked devices appear as buttons on top; a click makes one the
  default output for all roles (IPolicyConfig)
- short labels ("Speakers"), the part in parentheses when they clash

Co-Authored-By: ...
```

## README

- English; concise and factual, written for a user first and a contributor second.
  Order: what it is, Download, Install, Usage, How it works, Development.
  Build, test and release steps live in CONTRIBUTING.md, not in the README.
- No marketing words, no emoji, no restating the obvious. Prefer a short list or table to prose.
- Name buttons by their English UI label in bold: **Show hidden**.
- Keep the `<!--win-->` markers in the Download table: the release automation
  rewrites the version between them.
- Keep the icon credit (CC BY 4.0 requires it).
- Screenshots in `docs/` come from `SoundControl.exe --screenshots docs` (demo data, never the
  author's real devices or apps); regenerate them when the UI changes visibly.
- Update it in the same commit when behavior, commands or requirements change.

## Language

- The app UI is bilingual, Russian and English, chosen by the Windows display language
  (anything other than Russian falls back to English). Every user-facing string needs both:
  app: `SoundControl/Strings.cs` (`L.Name`; in XAML `{x:Static local:L.Name}`), never a raw
  literal in UI code; installer: `[CustomMessages]` / `[Messages]` in `installer/windows/setup.iss`.
- Code comments stay in Russian.

## Files

- `.ps1` and `.iss` files are UTF-8 **with BOM**: Windows PowerShell 5.1 and Inno Setup
  read BOM-less files as ANSI and break Cyrillic. Don't rewrite files with
  `Get-Content | Set-Content` in PowerShell 5.1 for the same reason; use the edit tools or sed.
