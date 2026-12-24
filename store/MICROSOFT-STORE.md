# Microsoft Store release

## Distribution route

PromptGlass is a traditional x64 WPF/WinForms desktop application targeting .NET Framework 4.8.1. The Store's Win32 installer submission route is the lowest-risk first release: it accepts an offline EXE installer and leaves the existing application process model intact.

This deliberately avoids changing the application to MSIX before package-specific behaviour has been tested. PromptGlass currently registers optional startup behaviour through the per-user Run registry key and launches the separately installed Claude Code CLI. A full MSIX conversion would need dedicated compatibility work for those behaviours.

The Inno Setup installer:
- Installs per-user under %LOCALAPPDATA%\Programs\PromptGlass.
- Requires no administrator elevation.
- Installs the already-built application and its licence; it does not download dependencies.
- Creates a Start Menu shortcut and offers an optional desktop shortcut.
- Registers an uninstaller.
- Removes PromptGlass's optional per-user startup Run value on uninstall.
- Does not install, update, or remove Claude Code.

## Build

Run the normal application build and tests first:

```powershell
.\build.ps1
```

Install Inno Setup 6, then compile the installer:

```powershell
& "$env:ProgramFiles(x86)\Inno Setup 6\ISCC.exe" /DAppVersion=1.0.0 .\installer\PromptGlass.iss
```

The output is dist\PromptGlass-Setup.exe. The installer supports silent installation with /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- and silent removal with the generated unins000.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-. Confirm the exact command lines in Partner Center's current EXE-installer submission flow. The GitHub Actions workflow `.github/workflows/release.yml` performs these steps on Windows and attaches the installer, portable ZIP and `SHA256SUMS.txt` to version-tagged GitHub releases.

## Microsoft Partner Center steps

1. Create or sign in to a Microsoft Partner Center developer account and complete publisher verification.
2. Reserve the exact product name PromptGlass.
3. Create a new Windows desktop application submission and choose the EXE installer option.
4. Publish a tagged GitHub release and provide the direct HTTPS URL for its PromptGlass-Setup.exe asset.
5. Complete the Store listing, age rating, category, support contact, privacy policy URL, screenshots and other required metadata.
6. Submit for certification and resolve any certification feedback.

The installer URL submitted to Partner Center must remain stable for the submission and return the installer binary directly. Do not replace an already-submitted release asset in place; publish a new version instead.

## Important product requirements to verify before submission

- PromptGlass requires a separately installed and authenticated Claude Code CLI. The installer intentionally does not bundle it or download it.
- The Store installer is limited to Windows 11 version 22H2 (build 22621) or later because .NET Framework 4.8.1 is included in those Windows versions. The portable ZIP retains its existing support policy; this installer intentionally avoids silently downloading or installing a framework prerequisite.
- Before submission, validate installation, first launch, global hotkey, tray menu, Claude discovery/launch, clipboard copy, startup opt-in, upgrade over an existing installation, and uninstall both with startup disabled and enabled.
- Verify that uninstall removes the startup entry and that no stale shortcut or broken startup registration remains.
- Run the Windows App Certification Kit and follow the current Partner Center certification requirements.
- The Store EXE-installer route does not provide MSIX-style Store-managed updates. Publish new installer versions and maintain the GitHub release/update instructions.

## References

- https://learn.microsoft.com/windows/apps/distribute-through-store/how-to-distribute-your-win32-app-through-microsoft-store
- https://learn.microsoft.com/windows/apps/package-and-deploy/choose-distribution-path
