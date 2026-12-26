using Microsoft.Extensions.Logging;
using Wayscriber.Config;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Services.Processes;
using Wayscriber.Services.Recording;

namespace Wayscriber.App;

/// <summary>The worker snapshots that own an unfinished-recording decision, including guarded refresh and discard.</summary>
internal sealed class RecordingConditions( ScreenRecording recorder, InteractionController controller, Action<OwnerResult> post, ILogger logger )
{
    private readonly ConditionRefresh _refresh = new( Task.CompletedTask );

    internal ScreenRecording Recorder => recorder;

    internal Task Work => _refresh.Work;

    internal void Track( Task work ) => _refresh.Join( work );

    internal void StartDiscovery( Task startup )
    {
        Track( startup );
        Discover( );
    }

    internal void Invalidate( ) => _refresh.Invalidate( );

    internal void Close( ) => _refresh.Close( );

    internal void Discover( ) => _refresh.Request( OfferKeptAsync );

    internal void Refresh( )
    {
        _refresh.Request( revision =>
        {
            Refresh( revision );

            return Task.CompletedTask;
        } );
    }

    private void Refresh( long revision )
    {
        RecordingFound? found = null;
        try
        {
            found = new RecordingFound( recorder.InspectUnfinished( ), revision );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            logger.LogWarning( error, "Could not refresh unfinished recordings." );
        }
        finally
        {
            post( new RecordingRefreshed( found, revision ) );
        }
    }

    internal void Accept( RecordingSignal signal )
    {
        if ( signal is RecordingDiscoveryRequested requested )
        {
            if ( _refresh.Request( OfferKeptAsync ) && requested.Deleted )
            {
                controller.Tell( controller.UiText.Decisions.Deleted );
            }

            return;
        }

        if ( signal is RecordingRefreshed refreshed )
        {
            if ( !_refresh.Complete( refreshed.Revision ) )
            {
                return;
            }

            if ( refreshed.Found is { } snapshot )
            {
                controller.RecordingFound( snapshot.Facts );
            }

            return;
        }

        if ( signal is RecordingFound found )
        {
            if ( _refresh.Complete( found.Revision ) )
            {
                controller.RecordingFound( found.Facts );
            }

            return;
        }

        _refresh.Invalidate( );
    }

    internal Task EndForShutdownAsync( )
    {
        Close( );

        return Task.WhenAll( Work, recorder.EndForShutdownAsync( ) );
    }

    internal void OfferKept( bool deleted = false ) => post( new RecordingDiscoveryRequested( deleted ) );

    private async Task OfferKeptAsync( long revision )
    {
        OwnerResult found = new RecordingRefreshed( null, revision );
        try
        {
            var takes = await recorder.FindUnfinishedAsync( CancellationToken.None )
                .ConfigureAwait( false );

            found = new RecordingFound( RecordingTake.Summarize( takes ), revision );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            logger.LogWarning( error, "Could not refresh unfinished recordings." );
        }
        finally
        {
            post( found );
        }
    }

    internal async Task DiscardAsync( string? condition )
    {
        var deleted = false;
        try
        {
            deleted = await recorder.DiscardAsync( condition, CancellationToken.None )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            logger.LogWarning( error, "Could not discard unfinished recordings." );
        }

        OfferKept( deleted );
    }

    internal static ScreenRecording CreateRecorder( AppPaths paths ) =>
        new( Path.Combine( paths.StateDirectory, Wayscriber.Config.PathNames.Recordings ), new ProcessRunner( ) );

}
