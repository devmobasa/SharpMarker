using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>Older gesture scenarios now prepare persisted settings through the production configuration boundary.</summary>
internal static class TouchTestConfig
{
    internal static AppConfig WithOptions( AppConfig config, TouchRuntimeOptions? options )
    {
        if ( options is null )
        {
            return config;
        }

        var fingerDrawing = options.Gestures && options.OneFingerMovesView ? FingerDrawing.Never : FingerDrawing.UnlessPenNearby;

        return config with
        {
            Touch = new( )
            {
                Gestures = options.Gestures,
                TwoFingerTapUndo = options.TwoFingerTapUndo,
                ThreeFingerTapRedo = options.ThreeFingerTapRedo,
                FingerDrawing = fingerDrawing
            }
        };
    }
}
