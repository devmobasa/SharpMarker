using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DeliveryPriorityTests
{
    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, TestSurfaceNames.Palette )]
    [InlineData( CommandNames.ToggleHelp, TestSurfaceNames.Help )]
    [InlineData( CommandNames.OpenSessionPanel, TestSurfaceNames.Sessions )]
    public void EscapeClosesTheOpenPanelAndKeepsSaving( string command, string surface )
    {
        var s = Saving( );
        s.Command( command );
        Assert.Contains( surface, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( surface, s.Surfaces );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
    }

    [Theory]
    [InlineData( TestKeys.CtrlK, TestSurfaceNames.Palette )]
    [InlineData( TestKeys.F1, TestSurfaceNames.Help )]
    public void PanelShortcutsAndEscapeUseTheRealRouterWhileSaving( string shortcut, string surface )
    {
        var s = Saving( );
        s.Key( shortcut );
        Assert.Contains( surface, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( surface, s.Surfaces );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
    }

    [Fact]
    public void EscapeCommitsTextAndKeepsSaving( )
    {
        var s = Saving( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Retained draft" );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "Retained draft", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
    }

    [Fact]
    public void ChipStaysInsideTheReservedStatusBandAndHasASeparateCancelButton( )
    {
        var s = Saving( );
        var nodes = s.App.Build( );
        var label = Assert.Single( nodes.Where( node => node.Payload is WidgetVisual { Label: "Saving screenshot…" } ) );
        Assert.InRange( label.Bounds.Top, s.App.State.Viewport.Size.Height - 32, s.App.State.Viewport.Size.Height );
        var cancel = Assert.Single( nodes.Where( node => node.Payload is WidgetVisual { Label: "Cancel", Kind: WidgetKind.ActionButton } ) );
        s
            .Press( label.Bounds.Center.X, label.Bounds.Center.Y )
            .Release( );

        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
        s
            .Press( cancel.Bounds.Center.X, cancel.Bounds.Center.Y )
            .Release( );

        Assert.Contains( s.Effects, effect => effect is CancelOperation );
    }

    [Fact]
    public void ClipboardDeliveryWarnsThatTheOverlayClosesOnCompletion( )
    {
        var s = Saving( "capture_clipboard_full" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Copying screenshot — closes when done" } );
    }

    private static Scenario Saving( string command = CommandNames.CaptureFileFull )
    {
        var s = Scenario
            .Start( )
            .Command( command );

        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );

        return s.Send( new AcquisitionFinished( 0, request.Operation ) );
    }
}
