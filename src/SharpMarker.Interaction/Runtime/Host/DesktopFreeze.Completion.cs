using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DesktopFreeze
{
    /// <summary>A timed-out zoom restores its view; a user capture shares touch's report when a gesture borrowed it.</summary>
    internal void EndStrandedCapture( InteractionRuntime owner )
    {
        EndUserHold( );
        SettleZoom( owner );
        owner.Publisher.Question?.CaptureFailed( );
        TellCaptureFailure( owner, owner.UiText.RuntimeNotices.DesktopFreezeTimedOutTryAgain );
    }

    /// <summary>
    /// A freeze for a view that has gone is released without a notice unless a touch lease still owns its failure report.
    /// An explicit user hold and Copy text from screen accept
    /// this freeze at any zoom, and give up with it when it fails.
    /// </summary>
    internal Outcome Complete( InteractionRuntime owner, OperationCompletion<FrozenCaptured> completion )
    {
        if ( !completion.TryGetValue( out var captured ) )
        {
            SettleZoom( owner );
            state.Freeze.EndUserHold( );
            owner.Publisher.Question?.CaptureFailed( );
            var capturing = owner.RegionPicking.Picking && state.Viewport.Frozen is null && owner.RegionPicking.Purpose is not TextPurpose;
            var waiting = owner.RegionPicking.Picking && state.Viewport.Frozen is null ? owner.RegionPicking.End( "" ) : Outcome.Consumed;
            var message = capturing ? owner.UiText.RuntimeNotices.RegionCaptureNeedsExactCapture : completion.Describe( owner.UiText );
            TellCaptureFailure( owner, message );
            state.Surfaces.Remove( OperationSpecs.For( OperationSlot.ZoomFreeze ).Surface );

            return waiting.Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
        }

        if ( captured.Scene != state.Scene.Id ||
             !state.Freeze.IsHeld( FreezeHolders.User | FreezeHolders.Zoom | FreezeHolders.Picker | FreezeHolders.Touch ) ||
             !state.Backdrop.IsLive && !(owner.RegionPicking.Picking && owner.RegionPicking.Purpose is ScreenshotPurpose) )
        {
            SettleZoom( owner );
            owner.Scenes.TouchView.TryReportCaptureFailure( );
            state.Freeze.EndUserHold( );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        // An explicit freeze must also serve later blurs without another capture; display-only zoom pixels cannot do that.
        if ( state.Freeze.HeldByUser && !captured.Background.Verified )
        {
            SettleZoom( owner );
            state.Freeze.EndUserHold( );
            TellCaptureFailure( owner, owner.UiText.RuntimeNotices.FreezeScreenRequiresAVerifiedCaptureOfThisOutput );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        if ( !captured.Background.Verified && owner.Publisher.Question is { } question )
        {
            question.CaptureFailed( );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        owner.RegionPicking.ClaimFreeze( captured.Background.Asset );
        state.Freeze.Show( captured.Background );
        ChangeZoomBefore( null );
        if ( state.Freeze.HeldByUser )
        {
            var caption = state.Freeze.OfOneMonitor ? owner.UiText.RuntimeNotices.MonitorFrozen : owner.UiText.RuntimeNotices.ScreenFrozen;
            owner.Results.Frozen( caption );
        }
        else if ( captured.LowerResolution )
        {
            state.Notices.Tell( owner.UiText.Workers.Messages[WorkerNoticeId.PortalZoomLowerResolution] );
        }

        return Outcome.With( new InstallFrozenAsset( captured.Background.Asset, captured.Png, captured.Pixels ) { Tiles = captured.TilePixels } );
    }

    private void TellCaptureFailure( InteractionRuntime owner, string message )
    {
        if ( !owner.Scenes.TouchView.TryReportCaptureFailure( message ) )
        {
            state.Notices.Tell( message );
        }
    }

}
