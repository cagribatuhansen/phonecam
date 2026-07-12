using System.Diagnostics;
using System.IO;
using System.Windows;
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
                    _pipeline = new FramePipeline(_vcam, 1280, 720, 30);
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
        if (frame.Format != DecodedPixelFormat.I420) return;
        byte[] bgra = I420ToBgra(frame.Data, frame.Width, frame.Height);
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
