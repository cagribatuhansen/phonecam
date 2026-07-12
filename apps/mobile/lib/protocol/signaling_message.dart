import 'dart:convert';

/// Wire-level protocol constants. Mirror of PhoneCam.Core.Protocol.ProtocolConstants
/// and shared/schemas. Keep in sync with the Windows host.
class ProtocolConstants {
  static const int protocolVersion = 1;
  static const String serviceType = '_phonecam._tcp.local';
  static const int defaultSignalingPort = 43100;
  static const int defaultDiscoveryPort = 43101;
  static const int maxMessageBytes = 256 * 1024;
}

/// Message types, serialized as lower_snake_case to match the host.
class MessageType {
  static const String discovery = 'discovery';
  static const String pairRequest = 'pair_request';
  static const String pairChallenge = 'pair_challenge';
  static const String pairConfirm = 'pair_confirm';
  static const String pairSuccess = 'pair_success';
  static const String sessionStart = 'session_start';
  static const String offer = 'offer';
  static const String answer = 'answer';
  static const String iceCandidate = 'ice_candidate';
  static const String streamConfig = 'stream_config';
  static const String streamStatus = 'stream_status';
  static const String heartbeat = 'heartbeat';
  static const String stats = 'stats';
  static const String error = 'error';
  static const String disconnect = 'disconnect';
  static const String reconnectRequest = 'reconnect_request';
}

/// Versioned signaling envelope. Decoding is defensive: malformed input throws a
/// [FormatException] that callers catch, never crashing the app.
class SignalingMessage {
  final int protocolVersion;
  final String messageType;
  final String? sessionId;
  final String? deviceId;
  final int timestamp;
  final int nonce;
  final Map<String, dynamic> payload;

  SignalingMessage({
    required this.messageType,
    this.sessionId,
    this.deviceId,
    this.nonce = 0,
    Map<String, dynamic>? payload,
    int? timestamp,
    this.protocolVersion = ProtocolConstants.protocolVersion,
  })  : payload = payload ?? const {},
        timestamp = timestamp ?? DateTime.now().millisecondsSinceEpoch;

  Map<String, dynamic> toJson() => {
        'protocolVersion': protocolVersion,
        'messageType': messageType,
        if (sessionId != null) 'sessionId': sessionId,
        if (deviceId != null) 'deviceId': deviceId,
        'timestamp': timestamp,
        'nonce': nonce,
        'payload': payload,
      };

  String encode() => jsonEncode(toJson());

  /// Parses an incoming frame. Throws [FormatException] on malformed/oversized/
  /// version-mismatched input so the caller can handle it uniformly.
  static SignalingMessage decode(String raw) {
    if (raw.isEmpty) throw const FormatException('empty');
    if (raw.length > ProtocolConstants.maxMessageBytes) {
      throw const FormatException('too_large');
    }
    final map = jsonDecode(raw);
    if (map is! Map<String, dynamic>) throw const FormatException('not_object');
    final version = map['protocolVersion'];
    if (version != ProtocolConstants.protocolVersion) {
      throw FormatException('version_mismatch: $version');
    }
    final type = map['messageType'];
    if (type is! String) throw const FormatException('missing_type');
    return SignalingMessage(
      protocolVersion: version as int,
      messageType: type,
      sessionId: map['sessionId'] as String?,
      deviceId: map['deviceId'] as String?,
      timestamp: (map['timestamp'] ?? 0) as int,
      nonce: (map['nonce'] ?? 0) as int,
      payload: (map['payload'] as Map?)?.cast<String, dynamic>() ?? {},
    );
  }
}
