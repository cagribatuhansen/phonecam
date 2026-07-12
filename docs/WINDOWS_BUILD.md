# Windows Build

## What builds with just the .NET 8 SDK (no extra tooling)

The managed core — protocol, signaling, discovery, headless host, and the full test
suite — builds and runs with only the .NET 8 SDK installed.

```powershell
.\scripts\verify-environment.ps1        # capability report
.\scripts\build-windows.ps1             # restore + build + test (47 tests)
# or manually:
dotnet build apps\windows\PhoneCam.sln
dotnet test  apps\windows\PhoneCam.sln
dotnet run   --project apps\windows\PhoneCam.Host -- --binding localhost
```

Host CLI flags: `--port <tcp>`, `--discovery-port <udp>`, `--binding <+|localhost|IP>`,
`--name <deviceName>`.

## Full desktop app (WPF) and native components

The WPF UI (`PhoneCam.Desktop`) and the native projects require more:

| Need | For |
|------|-----|
| Windows OS build target (`-r win-x64`, WPF workload) | `PhoneCam.Desktop` (WPF) |
| Visual Studio 2022 + Desktop C++ + Windows 11 SDK | native libwebrtc & virtual camera |
| CMake + Ninja | native build orchestration |
| depot_tools / prebuilt libwebrtc | `native/webrtc` |

```powershell
# WPF app (on a machine with the Windows targeting pack):
dotnet build apps\windows\PhoneCam.Desktop -r win-x64

# Native (virtual camera + webrtc bridge):
cmake -S native\windows-media -B native\windows-media\build -G Ninja -DCMAKE_BUILD_TYPE=Release
cmake --build native\windows-media\build --config Release
cmake -S native\webrtc -B native\webrtc\build -G Ninja -DCMAKE_BUILD_TYPE=Release
cmake --build native\webrtc\build --config Release
```

## Notes

- `Directory.Build.props` enables nullable, implicit usings, and
  **warnings-as-errors** across the solution.
- The managed core targets `net8.0` (cross-platform for CI); the WPF app and native
  interop are Windows-only. DPAPI storage is guarded by `OperatingSystem.IsWindows()`.
- Binding the signaling server to all interfaces (`--binding +`) needs an http.sys
  urlacl (added by `setup-windows.ps1` or the installer) or elevation. `localhost`
  needs neither and is ideal for local testing.
