using System.Collections.Immutable;

namespace SharpMarker.Services.Recording;

public sealed partial class ScreenRecording
{
    public async Task DiscardAsync( CancellationToken stop ) => await DiscardAsync( null, stop )
        .ConfigureAwait( false );

    /// <summary>
    /// Deletes the takes the card described, after checking that they are still the takes it described. A folder the description does not
    /// count, such as one without a video, is left alone, and so is a take being saved, which wins over the card that offered it.
    /// </summary>
    /// <returns>Whether every take the card described was deleted: false when the card no longer describes them or one is being saved.</returns>
    public async Task<bool> DiscardAsync( string? condition, CancellationToken stop )
    {
        var takes = await StoppedLeftoversAsync( stop )
            .ConfigureAwait( false );

        var described = RecordingTake.Describe( takes );
        if ( condition is not null && RecordingTake.Summarize( described )?.Condition != condition )
        {
            return false;
        }

        var deletedAll = true;
        foreach ( var take in takes )
        {
            if ( !IsDescribed( take, described ) )
            {
                continue;
            }

            if ( !TryHold( take ) )
            {
                deletedAll = false;

                continue;
            }

            try
            {
                take.Delete( );
            }
            finally
            {
                Release( take );
            }
        }

        return deletedAll;
    }

    private static bool IsDescribed( RecordingTake take, ImmutableArray<RecordingTakeInfo> described ) => described.Any( take.IsDescribedBy );
}
