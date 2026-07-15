/// Fine-grained connection lifecycle shown in the UI. Shared by Android and iOS.
enum ConnectionPhase {
  idle,
  connecting,
  pairing,
  paired,
  preparingMedia,
  creatingOffer,
  waitingForAnswer,
  iceChecking,
  connected,
  streaming,
  reconnecting,
  disconnected,
  error,
}

extension ConnectionPhaseLabel on ConnectionPhase {
  /// Short human label (English key; localize in the UI layer if needed).
  String get label => switch (this) {
        ConnectionPhase.idle => 'Idle',
        ConnectionPhase.connecting => 'Connecting',
        ConnectionPhase.pairing => 'Pairing',
        ConnectionPhase.paired => 'Paired',
        ConnectionPhase.preparingMedia => 'Preparing media',
        ConnectionPhase.creatingOffer => 'Creating offer',
        ConnectionPhase.waitingForAnswer => 'Waiting for answer',
        ConnectionPhase.iceChecking => 'ICE checking',
        ConnectionPhase.connected => 'Connected',
        ConnectionPhase.streaming => 'Streaming',
        ConnectionPhase.reconnecting => 'Reconnecting',
        ConnectionPhase.disconnected => 'Disconnected',
        ConnectionPhase.error => 'Error',
      };

  bool get isActive =>
      this != ConnectionPhase.idle &&
      this != ConnectionPhase.disconnected &&
      this != ConnectionPhase.error;
}
