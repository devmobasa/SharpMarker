using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Portals;
using LoggingLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private static readonly TimeSpan OutputLookupShutdownTimeout = TimeSpan.FromSeconds( 3 );

    private Task _openFolderWork = Task.CompletedTask;

    public void Handle( OwnerResult result )
    {
        using ( result )
        {
            HandleDiagnostic( result );
            if ( TryAnswer( result ) )
            {
                return;
            }

            if ( !TryHandleInParticipant( result ) )
            {
                HandleOwn( result );
            }
        }

        Overlay?.RequestFrame( );
    }

    /// <summary>
    /// Workers' answers that manage their own frame requests, including onboarding, output lookup, and desktop appearance.
    /// </summary>
    private bool TryAnswer( OwnerResult result )
    {
        if ( result is PortalLayoutRequest layout )
        {
            layout.Answer( PortalLayout.Snapshot( Overlay ) );

            return true;
        }

        if ( result is RemoteAsked remote )
        {
            HandleRemote( remote );
            if ( remote.Request.Kind == RemoteRequestKind.Command )
            {
                Overlay?.RequestFrame( );
            }

            return true;
        }

        if ( result is OnboardingFound found )
        {
            Onboarding.Configure( found, _context, Desktop, _failures.OpeningFinished );

            return true;
        }

        if ( result is InstalledReleaseFound release )
        {
            Onboarding.OfferReleaseNotice( release, _context );

            return true;
        }

        foreach ( var participant in _participants )
        {
            if ( participant.TryAnswer( result ) )
            {
                return true;
            }
        }

        return false;
    }

    private bool TryHandleInParticipant( OwnerResult result )
    {
        foreach ( var participant in _participants )
        {
            if ( participant.TryHandle( result ) )
            {
                return true;
            }
        }

        return false;
    }

    private bool TryHandleInParticipant( Effect effect )
    {
        foreach ( var participant in _participants )
        {
            if ( participant.TryHandle( effect ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The results the application handles itself; the owner asks the overlay for a frame after each.</summary>
    private void HandleOwn( OwnerResult result )
    {
        switch ( result )
        {
            case ServiceProgress progress:
                // Progress settles as any input does, so a tip that comes due on it is saved.
                var outcome = _controller.Handle( new OperationProgress( _time.GetTimestamp( ), progress.Operation, progress.Done, progress.Total ) );
                foreach ( var effect in outcome.Effects )
                {
                    Effects( effect );
                }

                break;
            case ServiceCompleted service:
                _workers.Complete( service.Operation );
                try
                {
                    if ( _controller.State.Operations.TrySlot( service.Operation, out var slot ) && slot == OperationSlot.Configurator )
                    {
                        Onboarding.ReadReleaseNotice( _context, _failures.OpeningFinished, afterSettings: true );
                    }

                    Capture.CompleteAcquisition( service.Operation );
                }
                finally
                {
                    // Presentation can fail while remapping a closed dialog. Its worker still answered, so never drop the retirement.
                    HandleService( service );
                }

                break;
        }
    }

    public void Effects( Effect effect )
    {
        if ( TryHandleInParticipant( effect ) )
        {
            return;
        }

        switch ( effect )
        {
            case SaveOnboarding onboarding:
                Onboarding.Save( Settings, onboarding.Document );

                break;
            case ReleaseOperationResult release:
                release.Result.Dispose( );

                break;
            case RefusedOperationResult refused:
                _logger.LogWarning( "Operation {Operation} in slot {Slot} returned {Payload}, not {Expected}; the result was refused.", refused.Operation.Value,
                    OperationSpecs.For( refused.Slot )
                        .Name, refused.Result.PayloadType.Name, OperationSpecs.For( refused.Slot )
                        .PayloadType.Name );

                refused.Result.Dispose( );

                break;
            case OpenFolder folder:
                OpenFolderOf( folder );

                break;
            case CancelOperation cancel:
                Capture.Cancel( cancel.Operation );
                Sessions.CancelSessionFile( cancel.Operation );
                _workers.Cancel( cancel.Operation );

                break;
            default:
                _logger.LogWarning( "No owner runs the effect {Effect}; the user is told the feature is unavailable.", effect.GetType( ).Name );
                var unavailable = UnavailableFeature( effect );
                _controller.Tell( unavailable.Format( _controller.UiText ) );
                if ( effect is OperationRequest request )
                {
                    ApplyCompletion( request.Operation, request.Fail( unavailable ) );
                }

                break;
        }
    }

    private static WorkerNotice UnavailableFeature( Effect effect ) => effect switch
    {
        OpenFileDialog => new FixedWorkerNotice( WorkerNoticeId.ImageImportUnavailable ),
        SessionFileRequest => new FixedWorkerNotice( WorkerNoticeId.SessionOperationUnavailable ),
        LoadImage => new FixedWorkerNotice( WorkerNoticeId.PageImageReloadUnavailable ),
        _ => new FixedWorkerNotice( WorkerNoticeId.FeatureUnavailable )
    };

    /// <summary>
    /// Checks an unverified file before hiding, then opens its folder on a worker through the desktop portal.
    /// </summary>
    private void OpenFolderOf( OpenFolder folder )
    {
        var file = folder.File;
        if ( !folder.FileVerified && !File.Exists( file ) )
        {
            _controller.Tell( _controller.UiText.Workers.Messages[WorkerNoticeId.FolderNotOpened] );
            Overlay?.RequestFrame( );

            return;
        }

        Showing.TryHandle( new Exit( nameof( OpenFolder ) ) );
        var opening = Task.Run( ( ) => LaunchSavedFolderAsync( file ) );
        _openFolderWork = _openFolderWork.IsCompleted ? opening : Task.WhenAll( _openFolderWork, opening );
    }

    private async Task LaunchSavedFolderAsync( string file )
    {
        WorkerNotice? failure;
        try
        {
            failure = await new PortalFolderOpener( _logger )
                .OpenAsync( file, CancellationToken.None )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            failure = new DiagnosticWorkerNotice( error.Message );
        }

        if ( failure is not null )
        {
            _logger.LogWarning( "Could not open the folder of {File}: {Reason}.", file, failure.Diagnostic );
        }
    }

    public void Dispose( )
    {
        Showing?.CancelOutputLookup( );
        Onboarding?.Cancel( );

        // A construction that failed before it had a logger has nothing to wait for either.
        var shutdown = _shutdown ?? new( Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance );
        try
        {
            // Each wait that times out or fails is logged, as a shutdown step is, so the disposal after it still runs.
            shutdown.Run( ( ) => ShutdownWait.For( Showing?.OutputLookups ?? Task.CompletedTask, OutputLookupShutdownTimeout ) );

            // The onboarding load may still be writing a new profile's state. Give it a bounded chance to finish.
            shutdown.Run( ( ) => ShutdownWait.For( Onboarding?.LoadWork ?? Task.CompletedTask, TimeSpan.FromSeconds( 5 ) ) );
            shutdown.Run( ( ) => ShutdownWait.For( Onboarding?.ReleaseNoticeWork ?? Task.CompletedTask, TimeSpan.FromSeconds( 5 ) ) );
            shutdown.Run( ( ) => Desktop?.Stop( ) );
            Showing?.DisposeOverlay( );
            _workers?.Dispose( );
            Capture?.Dispose( );
            Desktop?.Dispose( );
            Onboarding?.Dispose( );
        }
        finally
        {
            try
            {
                _persistence?.Dispose( );
            }
            finally
            {
                try
                {
                    _completions?.Dispose( );
                }
                finally
                {
                    try
                    {
                        _text?.Dispose( );
                    }
                    finally
                    {
                        _logs?.Dispose( );
                    }
                }
            }
        }
    }
}
