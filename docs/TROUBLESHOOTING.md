# Troubleshooting

### Host fails to start: "Access is denied" / HttpListener on `+`
Binding all interfaces needs an http.sys urlacl or elevation. Run
`scripts\setup-windows.ps1` (elevated) once, or start with `--binding localhost` for
local testing.

### Phone can't find the PC
- Confirm both are on the **same** Wi-Fi/subnet and it isn't an "AP isolation"/guest
  network (which blocks device-to-device traffic).
- Check the firewall rule exists for the **Private** profile (setup script / installer).
- The host prints the LAN IP it advertises — if it shows a Hyper-V/WSL address,
  something is wrong with adapter detection; use QR or manual IP with the correct IP.

### Pairing fails
- PIN expires after 2 minutes — start pairing again on the PC.
- Too many attempts → rate limited; wait and retry.
- Clock skew > 30 s between devices can trip replay freshness; sync time.

### "PhoneCam Virtual Camera" not in the app list
- Ensure the native DLL was built and registered (`install-virtual-camera.ps1`,
  elevated). On Windows 10, some MediaFoundation-only apps won't list a DirectShow
  device — see WINDOWS_VIRTUAL_CAMERA.md.
- Some apps cache the camera list; restart the consuming app.

### Video is choppy / low quality
- Adaptive quality drops on loss/jitter/thermal; check the stats panel. Move closer to
  the AP or switch to 5 GHz. High/Ultra need more bandwidth and a capable phone.

### High latency
- Prefer 5 GHz; avoid VPNs on either device (they add hops and can defeat host ICE
  candidates). Close other heavy network users.

### SmartScreen blocks the installer
Expected for unsigned/low-reputation builds. Use a code-signed build for production
(INSTALLER.md §Signing), or choose "More info → Run anyway" for a build you trust.

### Diagnostics
Use **Create diagnostic bundle** in the app: logs, system info, settings, WebRTC
stats and virtual-camera registration status, with secrets masked.
