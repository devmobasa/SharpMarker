using System.Collections.Immutable;

namespace SharpMarker.Services.Recording;

public sealed partial class ScreenRecording
{
    public async Task DiscardAsync( CancellationToken stop ) => await DiscardAsync( null, stop )
        .ConfigureAwait( false );

    /// <summary>
    /// Deletes the takes the card described, after checking that they are still the takes it described. A folder the description does not
    /// count, such as one without a video, is left alone.
    /// </summary>
    public async Task<bool> DiscardAsync( string? condition, CancellationToken stop )
    {
        var takes = await StoppedLeftoversAsync( stop )
            .ConfigureAwait( false );

        var described = RecordingTake.Describe( takes );
        if ( condition is not null && RecordingTake.Summarize( described )?.Condition != condition )
        {
            return false;
        }

        foreach ( var take in takes )
        {
            if ( IsDescribed( take, described ) )
            {
                take.Delete( );
            }
        }

        return true;
    }

    private static bool IsDescribed( RecordingTake take, ImmutableArray<RecordingTakeInfo> described ) => described.Any( take.IsDescribedBy );
}
