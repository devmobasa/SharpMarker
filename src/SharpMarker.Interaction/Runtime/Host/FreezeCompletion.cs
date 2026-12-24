using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Ends a desktop freeze capture and tells the user.</summary>
internal sealed class FreezeCompletion( AppState state, ICommandQueries runtime, DocumentPublisher publisher, RegionPicking picking,
    SceneCommands scenes, ResultNotices results, Action<Viewport> changeView )
{
    /// <summary>A timed-out zoom restores its view; a user capture shares touch's report when a gesture borrowed it.</summary>
    internal void EndStrandedCapture( )
    {
        state.Freeze.EndUserHold( );
        SettleZoom( );
        publisher.Question?.CaptureFailed( );
        TellCaptureFailure( runtime.UiText.RuntimeNotices.DesktopFreezeTimedOutTryAgain );
    }

    /// <summary>
    /// A freeze for a view that has gone is released without a notice unless a touch lease still owns its failure report.
    /// An explicit user hold and Copy text from screen accept
    /// this freeze at any zoom, and give up with it when it fails.
    /// </summary>
    internal Outcome Complete( OperationCompletion<FrozenCaptured> completion )
    {
        if ( !completion.TryGetValue( out var captured ) )
        {
            SettleZoom( );
            state.Freeze.EndUserHold( );
            publisher.Question?.CaptureFailed( );
            var capturing = picking.Picking && state.Viewport.Frozen is null && picking.Purpose is not TextPurpose;
            var waiting = picking.Picking && state.Viewport.Frozen is null ? picking.End( "" ) : Outcome.Consumed;
            var message = capturing ? runtime.UiText.RuntimeNotices.RegionCaptureNeedsExactCapture : completion.Describe( runtime.UiText );
            TellCaptureFailure( message );
            state.Surfaces.Remove( OperationSpecs.For( OperationSlot.ZoomFreeze ).Surface );

            return waiting.Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
        }

        if ( captured.Scene != state.Scene.Id ||
             !state.Freeze.IsHeld( FreezeHolders.User | FreezeHolders.Zoom | FreezeHolders.Picker | FreezeHolders.Touch ) ||
             !state.Backdrop.IsLive && !(picking.Picking && picking.Purpose is ScreenshotPurpose) )
        {
            SettleZoom( );
            scenes.TouchView.TryReportCaptureFailure( );
            state.Freeze.EndUserHold( );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        // An explicit freeze must also serve later blurs without another capture; display-only zoom pixels cannot do that.
        if ( state.Freeze.HeldByUser && !captured.Background.Verified )
        {
            SettleZoom( );
            state.Freeze.EndUserHold( );
            TellCaptureFailure( runtime.UiText.RuntimeNotices.FreezeScreenRequiresAVerifiedCaptureOfThisOutput );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        if ( !captured.Background.Verified && publisher.Question is { } question )
        {
            question.CaptureFailed( );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        picking.ClaimFreeze( captured.Background.Asset );
        state.Freeze.Show( captured.Background );
        state.Freeze.ForgetZoom( );
        if ( state.Freeze.HeldByUser )
        {
            var caption = state.Freeze.OfOneMonitor ? runtime.UiText.RuntimeNotices.MonitorFrozen : runtime.UiText.RuntimeNotices.ScreenFrozen;
            results.Frozen( caption );
        }
        else if ( captured.LowerResolution )
        {
            state.Notices.Tell( runtime.UiText.Workers.Messages[WorkerNoticeId.PortalZoomLowerResolution] );
        }

        return Outcome.With( new InstallFrozenAsset( captured.Background.Asset, captured.Png, captured.Pixels ) { Tiles = captured.TilePixels } );
    }

    private void TellCaptureFailure( string message )
    {
        if ( !scenes.TouchView.TryReportCaptureFailure( message ) )
        {
            state.Notices.Tell( message );
        }
    }

    /// <summary>A capture that ended without pixels returns the previous view; success only releases the snapshot.</summary>
    private void SettleZoom( )
    {
        if ( state.Freeze.TakeViewBeforeZoom( ) is not { } before )
        {
            return;
        }

        if ( state.Viewport is { Zoom: > 1, Frozen: null } )
        {
            changeView( before );
        }
    }
}
