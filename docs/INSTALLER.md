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

## Build (on a machine with WiX v4)

```powershell
dotnet tool install --global wix
wix build installer\PhoneCam.wxs -o installer\out\PhoneCam.msi
# Portable:
dotnet publish apps\windows\PhoneCam.Desktop -c Release -r win-x64 --self-contained
```

## Signing (production) — stated plainly, not hidden

The `.msi` and native DLL **should be Authenticode-signed** with an OV/EV certificate
to avoid SmartScreen warnings. Certificates cost money (annual, from a CA) and are the
user's responsibility; the project itself is free/OSS. Unsigned installs work but show
SmartScreen prompts. See WINDOWS_VIRTUAL_CAMERA.md §Signing.
