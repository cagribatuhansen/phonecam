using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PhoneCam.Core.Protocol;
using PhoneCam.Core.Security;
using PhoneCam.Core.Storage;
using PhoneCam.Discovery;
using PhoneCam.Signaling;
using PhoneCam.VirtualCamera;
using PhoneCam.WebRTC;

namespace PhoneCam.Desktop;

/// <summary>
/// A selectable output quality. Drives BOTH the virtual camera's advertised format
/// and the resolution/fps requested from the phone via a stream_config message.
/// </summary>
public sealed record QualityPreset(string Name, int Width, int Height, int Fps)
{
    public override string ToString() => Name;

    public static readonly QualityPreset[] All =
    {
        new("480p 30 fps", 854, 480, 30),
        new("480p 60 fps", 854, 480, 60),
        new("720p 30 fps", 1280, 720, 30),
        new("720p 60 fps", 1280, 720, 60),
        new("1080p 30 fps", 1920, 1080, 30),
        new("1080p 60 fps", 1920, 1080, 60),
        new("1440p 30 fps", 2560, 1440, 30),
        new("1440p 60 fps", 2560, 1440, 60),
        new("4K 30 fps", 3840, 2160, 30),
        new("4K 60 fps", 3840, 2160, 60),
    };

    /// <summary>Default: 720p30 — reliable on most phones and LANs.</summary>
    public static QualityPreset Default => All[2];
}

public partial class MainWindow : Window
{
    private WebSocketSignalingServer? _server;
    private SessionCoordinator? _coordinator;
    private PairingService? _pairing;
    private UdpDiscoveryResponder? _discovery;
    private SipSorceryWebRtcReceiver? _receiver;
    private IVirtualCamera? _vcam;
    private FramePipeline? _pipeline;
    private IPairedDeviceStore _store = null!;

    private WriteableBitmap? _previewBitmap;
    private int _frameCount;
    private QualityPreset _quality = QualityPreset.Default;
    private readonly DispatcherTimer _uiTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        try
        {
            QualityBox.ItemsSource = QualityPreset.All;
            QualityBox.SelectedItem = _quality;

            _store = OperatingSystem.IsWindows() ? new DpapiPairedDeviceStore() : new InMemoryPairedDeviceStore();
            _pairing = new PairingService(_store);

            string ip = NetworkInterfaces.GetPrimaryIp() ?? "127.0.0.1";
            _server = new WebSocketSignalingServer(ProtocolConstants.DefaultSignalingPort, "/ws", "+");
            try { _server.Start(); }
            catch
            {
                // Fall back to loopback if the machine URL reservation is missing.
                _server = new WebSocketSignalingServer(ProtocolConstants.DefaultSignalingPort, "/ws", "localhost");
                _server.Start();
            }

            _coordinator = new SessionCoordinator(_server, _pairing);
            _coordinator.State.Transitioned += (_, t) => Dispatch(() => StState.Text = t.To.ToString());

            _receiver = new SipSorceryWebRtcReceiver();
            _coordinator.WebRtcSignalReceived += async (_, ev) =>
            {
                try { await _receiver!.HandleRemoteSignalAsync(ev.Message, CancellationToken.None); } catch { }
            };
            _receiver.LocalSignal += async (_, msg) =>
            {
                try { await _server!.BroadcastAsync(msg, CancellationToken.None); } catch { }
            };
            _receiver.FrameDecoded += OnFrameDecoded;

            // Virtual camera (native, if built/registered).
            if (OperatingSystem.IsWindows() && NativeVirtualCamera.IsAvailable)
            {
                try
                {
                    _vcam = new NativeVirtualCamera();
                    _pipeline = new FramePipeline(_vcam, _quality.Width, _quality.Height, _quality.Fps);
                    _receiver.FrameDecoded += _pipeline.OnFrameDecoded;
                    VcamStatus.Text = "active";
                    VcamStatus.Foreground = (Brush)FindResource("Ok");
                }
                catch (Exception ex)
                {
                    VcamStatus.Text = "error";
                    VcamStatus.Foreground = (Brush)FindResource("Bad");
                    BottomStatus.Text = ex.Message;
                }
            }
            else
            {
                VcamStatus.Text = "not registered";
                VcamStatus.Foreground = (Brush)FindResource("Warn");
            }

            string hostId = Guid.NewGuid().ToString("N");
            _discovery = new UdpDiscoveryResponder(() => new DiscoveryBeacon
            {
                DeviceName = Environment.MachineName,
                Address = NetworkInterfaces.GetPrimaryIp() ?? ip,
                SignalingPort = ProtocolConstants.DefaultSignalingPort,
                HostId = hostId,
                AppVersion = "1.0.0",
            });
            _discovery.Start();

            NetStatus.Text = $"{ip}:{ProtocolConstants.DefaultSignalingPort}";
            NetStatus.Foreground = (Brush)FindResource("Ok");
            IssuePin();
            RefreshPairedList();

            _uiTimer.Tick += (_, _) =>
            {
                StFps.Text = _frameCount + " fps";
                StVcamFps.Text = (_vcam is { State: VirtualCameraState.Running } ? "30" : "-") + "";
                _frameCount = 0;
            };
            _uiTimer.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Startup error: " + ex.Message, "PhoneCam", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnFrameDecoded(object? sender, DecodedVideoFrame frame)
    {
        // The VP8 decoder emits packed BGR24; convert to BGRA for the WriteableBitmap.
        byte[] bgra = frame.Format switch
        {
            DecodedPixelFormat.Bgr24 => Bgr24ToBgra(frame.Data, frame.Width, frame.Height),
            DecodedPixelFormat.I420 => I420ToBgra(frame.Data, frame.Width, frame.Height),
            _ => Array.Empty<byte>(),
        };
        if (bgra.Length == 0) return;
        Dispatch(() =>
        {
            _frameCount++;
            PreviewHint.Visibility = Visibility.Collapsed;
            StRes.Text = $"{frame.Width}x{frame.Height}";
            if (_previewBitmap is null || _previewBitmap.PixelWidth != frame.Width || _previewBitmap.PixelHeight != frame.Height)
            {
                _previewBitmap = new WriteableBitmap(frame.Width, frame.Height, 96, 96, PixelFormats.Bgra32, null);
                Preview.Source = _previewBitmap;
            }
            _previewBitmap.WritePixels(new Int32Rect(0, 0, frame.Width, frame.Height), bgra, frame.Width * 4, 0);
        });
    }

    /// <summary>Packed BGR24 -> BGRA32 (just inserts the alpha byte).</summary>
    private static byte[] Bgr24ToBgra(byte[] bgr, int w, int h)
    {
        if (bgr.Length < w * h * 3) return Array.Empty<byte>();
        var bgra = new byte[w * h * 4];
        for (int i = 0, j = 0; i < w * h; i++, j += 3)
        {
            int o = i * 4;
            bgra[o] = bgr[j];         // B
            bgra[o + 1] = bgr[j + 1]; // G
            bgra[o + 2] = bgr[j + 2]; // R
            bgra[o + 3] = 255;
        }
        return bgra;
    }

    // BT.601 I420 -> BGRA for on-screen preview.
    private static byte[] I420ToBgra(byte[] i420, int w, int h)
    {
        int ySize = w * h, cW = w / 2;
        var bgra = new byte[w * h * 4];
        int uPlane = ySize, vPlane = ySize + ySize / 4;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int Y = i420[y * w + x] - 16;
                int ci = (y / 2) * cW + (x / 2);
                int U = i420[uPlane + ci] - 128;
                int V = i420[vPlane + ci] - 128;
                int r = (298 * Y + 409 * V + 128) >> 8;
                int g = (298 * Y - 100 * U - 208 * V + 128) >> 8;
                int b = (298 * Y + 516 * U + 128) >> 8;
                int o = (y * w + x) * 4;
                bgra[o + 0] = Clamp(b);
                bgra[o + 1] = Clamp(g);
                bgra[o + 2] = Clamp(r);
                bgra[o + 3] = 255;
            }
        }
        return bgra;
    }

    private static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);

    private void IssuePin()
    {
        string pin = _pairing!.BeginPairing();
        PinText.Text = pin;
        PinHint.Text = $"valid {(int)ProtocolConstants.PinLifetime.TotalMinutes} min";
    }

    private void RefreshPairedList()
    {
        PairedList.Items.Clear();
        foreach (var d in _store.GetAll())
            PairedList.Items.Add($"{d.DeviceName} ({d.Platform})");
    }

    /// <summary>
    /// Applies a new quality preset: re-opens the virtual camera at that format and
    /// asks the phone to capture/encode at it via a stream_config message. The phone
    /// may cap it to what its camera supports (e.g. 4K60 is not universal) — the
    /// pipeline letterboxes whatever actually arrives into the chosen format.
    /// </summary>
    private async void OnQualityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (QualityBox.SelectedItem is not QualityPreset preset || preset == _quality) return;
        _quality = preset;

        // 1) Re-open the virtual camera at the new format.
        if (_vcam is not null)
        {
            try
            {
                _pipeline?.Dispose();
                _pipeline = null;
                _vcam.Stop();
                _vcam.Start(preset.Width, preset.Height, preset.Fps);
                _pipeline = new FramePipeline(_vcam, preset.Width, preset.Height, preset.Fps);
                if (_receiver is not null) _receiver.FrameDecoded += _pipeline.OnFrameDecoded;
                VcamStatus.Text = "active";
                VcamStatus.Foreground = (Brush)FindResource("Ok");
            }
            catch (Exception ex)
            {
                VcamStatus.Text = "error";
                VcamStatus.Foreground = (Brush)FindResource("Bad");
                BottomStatus.Text = "Virtual camera: " + ex.Message;
            }
        }

        // 2) Ask the phone to send this resolution/fps.
        try
        {
            if (_server is not null && _server.Connections.Count > 0)
            {
                await _server.BroadcastAsync(SignalingMessage.Create(
                    MessageType.StreamConfig,
                    new StreamConfigPayload
                    {
                        Width = preset.Width,
                        Height = preset.Height,
                        Fps = preset.Fps,
                        Codec = "VP8",
                    }), CancellationToken.None);
                BottomStatus.Text = $"Requested {preset.Name} from the phone.";
            }
            else
            {
                BottomStatus.Text = $"{preset.Name} set. Connect a phone to apply.";
            }
        }
        catch (Exception ex)
        {
            BottomStatus.Text = "stream_config: " + ex.Message;
        }
    }

    private void OnNewPin(object sender, RoutedEventArgs e) => IssuePin();

    private void OnRemovePaired(object sender, RoutedEventArgs e)
    {
        var all = _store.GetAll();
        int i = PairedList.SelectedIndex;
        if (i >= 0 && i < all.Count) { _store.Remove(all[i].DeviceId); RefreshPairedList(); }
    }

    private void OnToggleVcam(object sender, RoutedEventArgs e)
    {
        if (_vcam is null) { BottomStatus.Text = "Virtual camera not available (build/register the native DLL)."; return; }
        if (_vcam.State == VirtualCameraState.Running)
        {
            _pipeline?.Dispose(); _pipeline = null; _vcam.Stop();
            VcamToggle.Content = "Enable virtual camera"; VcamStatus.Text = "disabled";
            VcamStatus.Foreground = (Brush)FindResource("TextDim");
        }
        else
        {
            _pipeline = new FramePipeline(_vcam, 1280, 720, 30);
            if (_receiver != null) _receiver.FrameDecoded += _pipeline.OnFrameDecoded;
            VcamToggle.Content = "Disable virtual camera"; VcamStatus.Text = "active";
            VcamStatus.Foreground = (Brush)FindResource("Ok");
        }
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneCam");
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void OnDiagnostics(object sender, RoutedEventArgs e)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneCam");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"diagnostic-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        File.WriteAllText(path,
            $"PhoneCam diagnostic\nOS: {Environment.OSVersion}\nMachine: {Environment.MachineName}\n" +
            $"Signaling: {NetStatus.Text}\nVirtual camera: {VcamStatus.Text}\n" +
            $"Paired devices: {_store.GetAll().Count}\n(secrets masked)\n");
        BottomStatus.Text = "Diagnostic saved: " + path;
    }

    private void OnSettings(object sender, RoutedEventArgs e)
        => MessageBox.Show(this, "Signaling port 43100, discovery 43101.\nPrivate network only.", "Settings");

    private void Dispatch(Action a)
    {
        if (Dispatcher.CheckAccess()) a();
        else Dispatcher.BeginInvoke(a);
    }

    private async void OnClosed(object? sender, EventArgs e)
    {
        _uiTimer.Stop();
        _pipeline?.Dispose();
        _vcam?.Dispose();
        if (_receiver != null) await _receiver.DisposeAsync();
        _coordinator?.Dispose();
        if (_discovery != null) await _discovery.DisposeAsync();
        if (_server != null) await _server.DisposeAsync();
    }
}
