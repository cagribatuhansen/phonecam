# Installer

Technology: **WiX Toolset v4** (MIT) → produces a signed `.msi`. A portable ZIP is
also produced for users who prefer no installer (the virtual camera then requires the
manual `install-virtual-camera.ps1` step, which needs admin).

## What the installer does

1. Installs the desktop app + native runtime (`PhoneCamVCam.dll`, WebRTC bridge).
2. Checks/installs the **Visual C++ Redistributable** if missing.
3. **Registers the virtual camera** (COM/DShow) — see WINDOWS_VIRTUAL_CAMERA.md.
4. Adds an http.sys **urlacl** for the signaling port and a **Private-profile**
   firewall rule (TCP signaling + UDP discovery). Public profile is left blocked; the
   user is told a firewall rule is being added.
5. Start-menu shortcut; desktop shortcut optional.
6. Requests elevation **only** for the steps that need it (COM registration,
   urlacl, firewall) — not for the file copy.

## Uninstall

- Unregisters the virtual camera and removes its CLSID registry keys.
- Removes the firewall rule and the urlacl.
- Removes the service if one was installed.
- Prompts to **keep or delete** user settings and paired-device store.

## Build (WiX v4+, tested with WiX 7)

The MSI packages the published host, so **publish first, then build the MSI**:

```powershell
dotnet tool install --global wix

# 1) Publish the self-contained host into installer\publish
dotnet publish apps\windows\PhoneCam.Host -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -o installer\publish

# 2) Build the MSI (verified: produces installer\out\PhoneCam.msi)
wix build installer\PhoneCam.wxs -o installer\out\PhoneCam.msi
```

This base authoring builds with **no extra WiX extensions**. The production bundle
adds firewall/urlacl/virtual-camera steps via the `WixToolset.Util` and
`WixToolset.Firewall` extensions (`wix extension add ...`); until then those steps are
handled by `scripts\setup-windows.ps1` and `scripts\install-virtual-camera.ps1`.

Portable alternative (no MSI): ship the `installer\publish` folder as a ZIP; the user
runs `PhoneCam.Host.exe` directly and the two scripts for firewall + virtual camera.

## Signing (production) — stated plainly, not hidden

The `.msi` and native DLL **should be Authenticode-signed** with an OV/EV certificate
to avoid SmartScreen warnings. Certificates cost money (annual, from a CA) and are the
user's responsibility; the project itself is free/OSS. Unsigned installs work but show
SmartScreen prompts. See WINDOWS_VIRTUAL_CAMERA.md §Signing.
