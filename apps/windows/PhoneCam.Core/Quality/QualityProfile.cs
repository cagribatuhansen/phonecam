namespace PhoneCam.Core.Quality;

/// <summary>An immutable video quality tier the stream can operate at.</summary>
public sealed record QualityProfile(string Name, int Width, int Height, int Fps, int MinBitrateKbps, int MaxBitrateKbps)
{
    public int Level { get; init; }

    public static readonly QualityProfile Low = new("low", 640, 360, 30, 400, 1200) { Level = 0 };
    public static readonly QualityProfile Balanced = new("balanced", 1280, 720, 30, 1500, 3500) { Level = 1 };
    public static readonly QualityProfile High = new("high", 1920, 1080, 30, 3500, 6000) { Level = 2 };
    public static readonly QualityProfile Ultra = new("ultra", 1920, 1080, 60, 6000, 10000) { Level = 3 };

    /// <summary>Ordered low-to-high. Ultra is gated on device capability, see <see cref="QualityController"/>.</summary>
    public static readonly IReadOnlyList<QualityProfile> Ladder = new[] { Low, Balanced, High, Ultra };

    public static QualityProfile ByName(string name) =>
        Ladder.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? Balanced;
}
