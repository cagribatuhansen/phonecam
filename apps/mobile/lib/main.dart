import 'package:flutter/material.dart';
import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;
import 'package:wakelock_plus/wakelock_plus.dart';

import 'discovery/udp_discovery.dart';
import 'pairing/pairing_crypto.dart';
import 'protocol/signaling_message.dart';
import 'signaling/signaling_client.dart';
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

  List<DiscoveredHost> _hosts = [];
  DiscoveredHost? _selected;
  SignalingClient? _signaling;
  WebRtcSender? _sender;
  String _status = 'Idle';
  bool _frontCamera = false;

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
    final host = _selected;
    final pin = _pinController.text.trim();
    if (host == null || pin.length < 4) return;

    final signaling = SignalingClient(onError: (e) => debugPrint('signaling: $e'));
    _signaling = signaling;
    await signaling.connect(host.address, host.signalingPort, path: host.wsPath);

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
    final sender = WebRtcSender(signaling: _signaling!, deviceId: _deviceId);
    _sender = sender;
    await sender.start(frontCamera: _frontCamera, width: 1280, height: 720, fps: 30, audio: false);
    _preview.srcObject = sender.localStream;
    setState(() => _status = 'Streaming to ${_selected!.deviceName}');
  }

  Future<void> _stop() async {
    await _sender?.stop();
    await _signaling?.dispose();
    await WakelockPlus.disable();
    setState(() => _status = 'Stopped');
  }

  @override
  void dispose() {
    _preview.dispose();
    _sender?.stop();
    _signaling?.dispose();
    _pinController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('PhoneCam'), actions: [
        IconButton(icon: const Icon(Icons.cameraswitch), onPressed: () => _sender?.switchCamera()),
        IconButton(icon: const Icon(Icons.flash_on), onPressed: () => _sender?.setTorch(true)),
      ]),
      body: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(_status, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          FilledButton.icon(onPressed: _discover, icon: const Icon(Icons.search), label: const Text('Find PC')),
          for (final h in _hosts)
            RadioListTile<DiscoveredHost>(
              value: h, groupValue: _selected,
              onChanged: (v) => setState(() => _selected = v),
              title: Text(h.deviceName), subtitle: Text('${h.address}:${h.signalingPort}'),
            ),
          TextField(
            controller: _pinController,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(labelText: 'PIN shown on PC'),
          ),
          const SizedBox(height: 8),
          Row(children: [
            Expanded(child: FilledButton(onPressed: _pairAndStream, child: const Text('Pair & Stream'))),
            const SizedBox(width: 8),
            Expanded(child: OutlinedButton(onPressed: _stop, child: const Text('Stop'))),
          ]),
          const SizedBox(height: 12),
          Expanded(child: RTCVideoView(_preview, mirror: _frontCamera)),
        ]),
      ),
    );
  }
}
