import 'dart:convert';
import 'package:crypto/crypto.dart';

/// Client side of the pairing handshake. Must reproduce PhoneCam.Core.Security
/// .PairingCrypto exactly: proof = base64url(HMAC-SHA256(utf8(pin), utf8(challenge)))
/// with padding stripped. Validated against shared/test-vectors.
class PairingCrypto {
  static String computeProof(String pin, String challenge) {
    final hmac = Hmac(sha256, utf8.encode(pin));
    final digest = hmac.convert(utf8.encode(challenge));
    return base64Url.encode(digest.bytes).replaceAll('=', '');
  }
}
