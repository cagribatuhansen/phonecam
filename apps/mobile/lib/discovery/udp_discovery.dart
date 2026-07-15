import 'dart:async';
import 'dart:convert';
import 'dart:io';
import '../protocol/signaling_message.dart';

/// A PhoneCam host found on the LAN.
class DiscoveredHost {
  final String deviceName;
  final String address;
  final int signalingPort;
  final String wsPath;
  final String hostId;

  DiscoveredHost(this.deviceName, this.address, this.signalingPort, this.wsPath,
      this.hostId);
}

/// UDP broadcast discovery client, mirroring PhoneCam.Discovery.UdpDiscoveryClient.
/// Broadcasts a probe and collects beacons for a short window, deduped by hostId.
class UdpDiscovery {
  final int port;
  UdpDiscovery({this.port = ProtocolConstants.defaultDiscoveryPort});

  Future<List<DiscoveredHost>> discover(
      {Duration timeout = const Duration(seconds: 2)}) async {
    final socket = await RawDatagramSocket.bind(InternetAddress.anyIPv4, 0);
    socket.broadcastEnabled = true;

    final probe = utf8
        .encode(jsonEncode({'service': 'phonecam', 'query': 'who-is-there'}));
    socket.send(probe, InternetAddress('255.255.255.255'), port);

    final found = <String, DiscoveredHost>{};
    final completer = Completer<List<DiscoveredHost>>();

    final sub = socket.listen((event) {
      if (event != RawSocketEvent.read) return;
      final dg = socket.receive();
      if (dg == null) return;
      try {
        final map = jsonDecode(utf8.decode(dg.data)) as Map<String, dynamic>;
        if (map['service'] != 'phonecam') return;
        final host = DiscoveredHost(
          (map['deviceName'] ?? '') as String,
          (map['address'] ?? dg.address.address) as String,
          (map['signalingPort'] ?? ProtocolConstants.defaultSignalingPort)
              as int,
          (map['wsPath'] ?? '/ws') as String,
          (map['hostId'] ?? dg.address.address) as String,
        );
        found[host.hostId] = host;
      } catch (_) {
        // ignore malformed beacon
      }
    });

    Timer(timeout, () {
      sub.cancel();
      socket.close();
      if (!completer.isCompleted) completer.complete(found.values.toList());
    });

    return completer.future;
  }
}
