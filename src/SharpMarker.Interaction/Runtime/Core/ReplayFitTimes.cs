using SharpMarker.Config;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>How long a replay lasts at a speed that fits it to a length.</summary>
internal static class ReplayFitTimes
{
    private const int ShortFitSeconds = 10;

    private const int LongFitSeconds = 30;

    internal static int FitSeconds( ReplaySpeed speed ) => speed == ReplaySpeed.FitTenSeconds ? ShortFitSeconds : LongFitSeconds;
}
