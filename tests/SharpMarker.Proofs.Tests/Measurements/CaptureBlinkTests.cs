using SharpMarker.Proofs.Measurements;

namespace SharpMarker.Proofs.Tests;

public sealed class CaptureBlinkTests
{
    /// <summary>A freeze's capture trace, as the application writes it, with or without the mark that its restore showed frozen pixels.</summary>
    private static string Trace( bool restoredFrozen )
    {
        var phases = new List<(string Phase, long Now, long Presented)>
        {
            ("hidden_commit", 1_000_000, 0),
            ("hidden_presented", 3_000_000, 3_200_000),
            ("barrier_presented", 3_300_000, 0),
            ("direct_ext", 30_000_000, 0),
            ("raster_done", 33_000_000, 0),
            ("restore_requested", 34_000_000, 0)
        };

        if ( restoredFrozen )
        {
            phases.Add( ("restore_frozen", 46_000_000, 0) );
        }

        phases.AddRange( [("restore_commit", 46_000_000, 0), ("restore_presented", 48_000_000, 48_500_000)] );

        return string.Join( "\n", phases.Select( entry => $"[capture] phase={entry.Phase} op=7 clock=1 now_ns={entry.Now} presented_ns={entry.Presented}" ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AFreezeRecordsWhetherItsFirstRestoredFrameShowedTheFrozenPixels( bool restoredFrozen )
    {
        var freeze = Assert.Single( CaptureBlink.Freezes( Trace( restoredFrozen ) ) );

        Assert.Equal( restoredFrozen, freeze["restored_frozen"]!.GetValue<bool>( ) );
        Assert.Equal( "ext", freeze["capture"]!.GetValue<string>( ) );
        Assert.Equal( 45.3, freeze["hidden_ms"]!.GetValue<double>( ) );
    }
}
