namespace PhoneCam.Core.Quality;

/// <summary>A point-in-time measurement fed to the adaptive quality controller.</summary>
public readonly record struct NetworkSample(
    double PacketLoss,      // 0..1
    double RttMs,
    double JitterMs,
    double EncoderDropRate, // 0..1, frames the encoder had to drop
    bool DecoderBehind,     // receiver cannot keep up
    bool ThermalThrottling, // phone reported hot state
    bool WifiWeak);
