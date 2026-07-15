import 'package:flutter/material.dart';
import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;
import 'package:wakelock_plus/wakelock_plus.dart';

import 'core/ice_configuration.dart';
import 'core/platform_environment.dart';
import 'discovery/udp_discovery.dart';
import 'media/media_source.dart';
import 'media/media_source_factory.dart';
import 'media/simulator_test_media_source.dart';
import 'pairing/pairing_crypto.dart';
import 'protocol/signaling_message.dart';
import 'signaling/signaling_client.dart';
import 'ui/test_pattern_view.dart';
import 'webrtc/webrtc_sender.dart';

void main() => runApp(const PhoneCamApp());

class PhoneCamApp extends StatelessWidget {
  const PhoneCamApp({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'PhoneCam',
        theme: ThemeData.dark(useMaterial3: true),
        home: const HomePage(),
      );
}

/// Minimal but functional flow: discover host → enter PIN → pair → stream.
/// The heavy media path lives in [WebRtcSender]; this widget wires it to the UI.
class HomePage extends StatefulWidget {
  const HomePage({super.key});
  @override
  State<HomePage> createState() => _HomePageState();
}

class _HomePageState extends State<HomePage> {
  final _deviceId = DateTime.now().microsecondsSinceEpoch.toString();
  final _preview = RTCVideoRenderer();
  final _pinController = TextEditingController();
  // Manual host entry. On the Android emulator, UDP broadcast discovery cannot cross
  // the AVD NAT, so the PC is reached at 10.0.2.2 (the emulator's alias for the host
  // loopback). On a real LAN this is the PC's Wi-Fi IP shown in the desktop app.
  final _hostController = TextEditingController(text: '10.0.2.2');
  final _portController = TextEditingController(text: '43100');

  List<DiscoveredHost> _hosts = [];
  DiscoveredHost? _selected;
  SignalingClient? _signaling;
  WebRtcSender? _sender;
  SimulatorTestMediaSource? _testSource;
  String _status = 'Idle';
  final bool _frontCamera = false;

  @override
  void initState() {
    super.initState();
    _preview.initialize();
  }

  Future<void> _discover() async {
    setState(() => _status = 'Discovering…');
    final hosts = await UdpDiscovery().discover();
    setState(() {
      _hosts = hosts;
      _status = hosts.isEmpty ? 'No PCs found' : 'Found ${hosts.length} PC(s)';
    });
  }

  Future<void> _pairAndStream() async {
    // Prefer a discovered host; otherwise use the manually typed IP/port.
    var host = _selected;
    if (host == null) {
      final ip = _hostController.text.trim();
      final port = int.tryParse(_portController.text.trim()) ?? 43100;
      if (ip.isNotEmpty) {
        host = DiscoveredHost('Manual PC', ip, port, '/ws', ip);
      }
    }
    final pin = _pinController.text.trim();
    if (host == null || pin.length < 4) {
      setState(() => _status = 'Enter host IP and a 4+ digit PIN');
      return;
    }
    _selected = host;

    final signaling =
        SignalingClient(onError: (e) => debugPrint('signaling: $e'));
    _signaling = signaling;
    await signaling.connect(host.address, host.signalingPort,
        path: host.wsPath);

    signaling.messages.listen((m) => _onMessage(m, pin));
    setState(() => _status = 'Pairing…');
    signaling.send(SignalingMessage(
      messageType: MessageType.pairRequest,
      deviceId: _deviceId,
      payload: {'deviceName': 'Phone', 'platform': 'android'},
    ));
  }

  Future<void> _onMessage(SignalingMessage m, String pin) async {
    switch (m.messageType) {
      case MessageType.pairChallenge:
        final challenge = m.payload['challenge'] as String;
        _signaling!.send(SignalingMessage(
          messageType: MessageType.pairConfirm,
          deviceId: _deviceId,
          payload: {'proof': PairingCrypto.computeProof(pin, challenge)},
        ));
        break;
      case MessageType.pairSuccess:
        await _startStreaming();
        break;
      case MessageType.error:
        setState(() => _status = 'Error: ${m.payload['message']}');
        break;
      default:
        await _sender?.handleRemote(m);
    }
  }

  Future<void> _startStreaming() async {
    setState(() => _status = 'Starting stream…');
    await WakelockPlus.enable();

    const env = DefaultPlatformEnvironment();
    final host = _selected!.address;
    final videoConfig = VideoConfig(
        frontCamera: _frontCamera, width: 1280, height: 720, fps: 30);
    // iOS Simulator -> animated test source; everything else -> real camera.
    final mediaSource = const MediaSourceFactory().create(env, videoConfig);
    _testSource = mediaSource is SimulatorTestMediaSource ? mediaSource : null;
    // Emulator workarounds are applied only for the Android AVD host; real
    // devices and iOS use standard trickle-ICE straight to the LAN IP.
    final iceConfig = IceConfiguration.forEnvironment(env, host);

    final sender = WebRtcSender(
      signaling: _signaling!,
      deviceId: _deviceId,
      iceConfig: iceConfig,
      mediaSource: mediaSource,
    );
    _sender = sender;
    await sender.start();
    _preview.srcObject = sender.localStream; // null for the test source
    setState(() => _status = mediaSource.isTestSource
        ? '${mediaSource.label} (no camera on Simulator)'
        : 'Streaming to ${_selected!.deviceName}');
  }

  Future<void> _stop() async {
    await _sender?.stop();
    await _signaling?.dispose();
    await WakelockPlus.disable();
    setState(() {
      _testSource = null;
      _status = 'Stopped';
    });
  }

  @override
  void dispose() {
    _preview.dispose();
    _sender?.stop();
    _signaling?.dispose();
    _pinController.dispose();
    _hostController.dispose();
    _portController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('PhoneCam'), actions: [
        IconButton(
            icon: const Icon(Icons.cameraswitch),
            onPressed: () => _sender?.switchCamera()),
        IconButton(
            icon: const Icon(Icons.flash_on),
            onPressed: () => _sender?.setTorch(true)),
      ]),
      body: Padding(
        padding: const EdgeInsets.all(12),
        child:
            Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(_status, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          FilledButton.icon(
              onPressed: _discover,
              icon: const Icon(Icons.search),
              label: const Text('Find PC (LAN)')),
          const SizedBox(height: 8),
          Row(children: [
            Expanded(
              flex: 3,
              child: TextField(
                controller: _hostController,
                decoration: const InputDecoration(
                    labelText: 'PC IP (emulator: 10.0.2.2)'),
              ),
            ),
            const SizedBox(width: 8),
            Expanded(
              child: TextField(
                controller: _portController,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(labelText: 'Port'),
              ),
            ),
          ]),
          for (final h in _hosts)
            RadioListTile<DiscoveredHost>(
              value: h,
              groupValue: _selected,
              onChanged: (v) => setState(() => _selected = v),
              title: Text(h.deviceName),
              subtitle: Text('${h.address}:${h.signalingPort}'),
            ),
          TextField(
            controller: _pinController,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(labelText: 'PIN shown on PC'),
          ),
          const SizedBox(height: 8),
          Row(children: [
            Expanded(
                child: FilledButton(
                    onPressed: _pairAndStream,
                    child: const Text('Pair & Stream'))),
            const SizedBox(width: 8),
            Expanded(
                child: OutlinedButton(
                    onPressed: _stop, child: const Text('Stop'))),
          ]),
          const SizedBox(height: 12),
          Expanded(
            child: _testSource != null
                ? TestPatternView(source: _testSource!)
                : RTCVideoView(_preview, mirror: _frontCamera),
          ),
        ]),
      ),
    );
  }
}
