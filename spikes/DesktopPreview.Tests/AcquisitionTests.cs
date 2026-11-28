using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class AcquisitionTests
{
    [AvaloniaFact]
    public void SuppressionKeepsTheOperationAndRestoresDrawThroughReadiness( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var policy = host.Session.Controller.State.Operations;
        var operation = policy.Admit( OperationSlot.Capture, UiText.English.Operations );

        var suppression = host.Panel.SuppressAcquisition( );

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.True( policy.IsBusy( OperationSlot.Capture ) );
        suppression.Dispose( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( policy.TrySlot( operation.Id, out _ ) );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public void NestedSuppressionRestoresTheOriginalHiddenOrPassThroughMode( bool visible )
    {
        using var host = new DisplayTestHost( );
        if ( visible )
        {
            host.Draw( );
            host.Session.SetPassthrough( true );
            EditingTestHost.Pump( );
        }
        else
        {
            host.Panel.HideOverlay( );
        }

        using var first = host.Panel.SuppressAcquisition( );
        var second = host.Panel.SuppressAcquisition( );
        first.Dispose( );
        Assert.False( host.Panel.IsInkVisible );
        second.Dispose( );
        EditingTestHost.Pump( );
        Assert.Equal( visible, host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void ExplicitHideOrSelectedDisplayChangeRevokesRestoration( bool displayChange )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var suppression = host.Panel.SuppressAcquisition( );
        if ( displayChange )
        {
            host.Displays.Items = [DisplayTestHost.BuiltIn with { BackingScale = 1 }];
            host.Panel.RefreshDisplays( );
        }
        else
        {
            host.Panel.HideOverlay( );
        }

        suppression.Dispose( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaTheory]
    [InlineData( true, false, true )]
    [InlineData( true, true, false )]
    [InlineData( false, true, false )]
    public void DisplayRemovalRestoresPreviouslyVisibleControlsButNeverRestoresInk( bool displayChange, bool explicitHide, bool restoreControls )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        using var ink = host.Panel.SuppressAcquisition( );
        using var controls = host.Panel.SuppressCaptureControls( );
        Assert.False( host.Panel.IsVisible );
        if ( explicitHide )
        {
            host.Panel.HideOverlay( );
        }

        if ( displayChange )
        {
            host.Displays.Items = [DisplayTestHost.External];
            host.Panel.RefreshDisplays( );
        }

        controls.Dispose( );
        ink.Dispose( );
        EditingTestHost.Pump( );
        Assert.Equal( restoreControls, host.Panel.IsVisible );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public void ReplacementAndDisposalCannotRestoreSuppressedInk( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var suppression = host.Panel.SuppressAcquisition( );
        host.Session.Restore( host.Session.Snapshot );
        suppression.Dispose( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );

        var late = host.Panel.SuppressAcquisition( );
        host.Panel.Dispose( );
        late.Dispose( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public void NestedAcquisitionDuringVisibilityNotificationCannotRevealAnOuterAcquisition( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var entered = false;
        host.Panel.StateChanged += ( ) =>
        {
            if ( entered )
            {
                return;
            }

            entered = true;
            using var nested = host.Panel.SuppressAcquisition( );
        };

        var outer = host.Panel.SuppressAcquisition( );

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        outer.Dispose( );
        EditingTestHost.Pump( );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void AnAcquisitionDuringAHoldThatIsTakingTheKeyboardRestoresDrawNotPassThrough( )
    {
        using var host = new HeldShortcutHost( );
        host.BeginHold( );
        Assert.True( host.Session.Controller.AcquiringInput );

        host.Panel.SuppressAcquisition( ).Dispose( );
        EditingTestHost.Pump( );
        host.Complete( );

        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public void UnrelatedDisplayAndSelectedDisplayMetadataChangesDoNotRevokeRestoration( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var suppression = host.Panel.SuppressAcquisition( );
        host.Displays.Items =
        [
            DisplayTestHost.BuiltIn with { Name = "Updated display name", IsPrimary = false },
            DisplayTestHost.External with { Bounds = new( -900, -200, 900, 600 ), IsPrimary = true }
        ];

        host.Panel.RefreshDisplays( );
        suppression.Dispose( );
        EditingTestHost.Pump( );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }
}
