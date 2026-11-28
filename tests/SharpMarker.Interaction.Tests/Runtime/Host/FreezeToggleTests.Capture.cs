using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FreezeToggleTests
{
    [Fact]
    public void TheShortcutCapturesOnceAtOneHundredPercentAndKeepsTheFreezeOutOfTheSession( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var session = s.Session;
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );

        s.PressDefaultKey( CommandNames.ToggleFreeze, "Ctrl+Shift+F" );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.False( capture.Redaction );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Equal( "Screen frozen", ResultButtonTests.Message( s ) );
        s.Advance( 9000 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "zoom-pill:live" );
        Assert.Single( s.Effects.OfType<InstallFrozenAsset>( ) );
        Assert.Same( session, s.Session );
        var restored = Scenario.Start( session: s.Session );
        Assert.Null( restored.App.State.Viewport.Frozen );
        Assert.Empty( restored.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( CommandNames.RedactionBlur, CommandNames.Undo )]
    [InlineData( CommandNames.RedactionBlur, CommandNames.DeleteSelected )]
    [InlineData( CommandNames.RedactionBlur, CommandNames.ClearCanvas )]
    [InlineData( CommandNames.RedactionPixelate, CommandNames.Undo )]
    [InlineData( CommandNames.RedactionPixelate, CommandNames.DeleteSelected )]
    [InlineData( CommandNames.RedactionPixelate, CommandNames.ClearCanvas )]
    public void AVisualRedactionUsesTheHeldPixelsAndRemovingItKeepsThem( string mode, string removal )
    {
        var s = Frozen( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( mode )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        if ( removal == CommandNames.DeleteSelected )
        {
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );
        }

        s.Command( removal );
        s.Move( 300, 400 ).Advance( 9000 );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "zoom-pill:live" );
    }

    [Theory]
    [InlineData( "toggle" )]
    [InlineData( "chip" )]
    [InlineData( "escape" )]
    [InlineData( "transparent" )]
    [InlineData( CommandNames.NewScene )]
    [InlineData( CommandNames.PreviousScene )]
    [InlineData( CommandNames.ToggleWhiteboard )]
    [InlineData( CommandNames.ToggleBlackboard )]
    [InlineData( "mode" )]
    [InlineData( "undo-background" )]
    [InlineData( "hide" )]
    public void EndingTheFreezeClearsItsHoldSoTheNextZoomEndsNormally( string how )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.NewScene );

        if ( how == "undo-background" )
        {
            // A page from before boards that was white until it went live again: undoing that shows the white board.
            var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
            var white = DocumentEdits.SetBackground( s.Session, s.Scene.Id, new BoardBackground( BoardColors.Whiteboard ), kinds ).Value;

            var live = DocumentEdits.SetBackground( white, s.Scene.Id, new InheritBackground( ), kinds ).Value;

            s = Scenario.Start( size: new( 1280, 800 ), session: live );
        }

        Freeze( s );
        s.Effects.Clear( );

        switch ( how )
        {
            case "toggle":
                s.Key( TestKeys.CtrlShiftF );

                break;
            case "chip":
                var chip = s
                    .App.Build( )
                    .Single( node => node.Key.Owner == "zoom-pill:live" ).Bounds.Center;

                s
                    .Press( chip.X, chip.Y )
                    .Release( );

                break;
            case "escape":
                s.Key( TestKeys.Escape );

                break;
            case "transparent":
                s.Key( TestKeys.CtrlShiftT );

                break;
            case "mode":
                s.Effects.AddRange( s.App.ApplyStart( "whiteboard" )
                    .Effects );

                break;
            case "undo-background":
                s.Command( CommandNames.Undo );

                break;
            case "hide":
                s.Effects.AddRange( s.App.Suspend( )
                    .Effects );

                break;
            default:
                s.Command( how );

                break;
        }

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.DoesNotContain( "Screen frozen", s.App.State.Notices.Text ?? "", StringComparison.Ordinal );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        s.Command( CommandNames.ReturnToTransparent );
        s.Command( CommandNames.ZoomIn );
        var zoom = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s
            .Complete( zoom, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) )
            .Command( CommandNames.ResetZoom );

        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( CommandNames.ResetZoom )]
    [InlineData( CommandNames.ZoomOut )]
    public void ZoomMagnifiesTheHeldImageAndReturningToOneHundredPercentKeepsIt( string back )
    {
        var s = Frozen( );
        s.Effects.Clear( );

        s.Command( CommandNames.ZoomIn );
        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        s.Command( back );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Effects.OfType<ClearFrozenAsset>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void EscapeResetsZoomThenClearsSelectionBeforeGoingLive( bool zoomed )
    {
        var s = Frozen( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var selected = Assert.Single( s.App.State.Selection );
        if ( zoomed )
        {
            s.Command( CommandNames.ZoomIn );
            Assert.True( s.App.State.Viewport.Zoom > 1 );
        }

        s.Effects.Clear( );
        if ( zoomed )
        {
            s.Key( TestKeys.Escape );
            Assert.Equal( 1, s.App.State.Viewport.Zoom );
            Assert.Equal( selected, Assert.Single( s.App.State.Selection ) );
            Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
            Assert.Empty( s.Effects.OfType<ClearFrozenAsset>( ) );
        }

        s.Key( TestKeys.Escape );
        Assert.Empty( s.App.State.Selection );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Empty( s.Effects.OfType<ClearFrozenAsset>( ) );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Single( s.Effects.OfType<ClearFrozenAsset>( ) );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }

    [Theory]
    [InlineData( CommandNames.NewScene )]
    [InlineData( CommandNames.PreviousScene )]
    [InlineData( CommandNames.ToggleWhiteboard )]
    [InlineData( CommandNames.ToggleBlackboard )]
    [InlineData( "mode" )]
    [InlineData( "hide" )]
    public void EndingAZoomedUserFreezeReturnsLiveWithoutRecapturing( string how )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene );

        Freeze( s );
        s.Command( CommandNames.ZoomIn );
        Assert.True( s.App.State.Viewport.Zoom > 1 );
        s.Effects.Clear( );

        if ( how == "mode" )
        {
            s.Effects.AddRange( s.App.ApplyStart( "whiteboard" )
                .Effects );
        }
        else if ( how == "hide" )
        {
            s.Effects.AddRange( s.App.Suspend( )
                .Effects );
        }
        else
        {
            s.Command( how );
        }

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( TestKeys.CtrlA )]
    [InlineData( TestKeys.Escape )]
    public void TextRecognitionBorrowsTheHeldFreeze( string end )
    {
        var s = Frozen( );
        s.Effects.Clear( );

        s
            .Key( TestKeys.CtrlShiftX )
            .Key( end );

        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Effects.OfType<ClearFrozenAsset>( ) );
        if ( end == TestKeys.CtrlA )
        {
            var read = Assert.Single( s.Effects.OfType<RecognizeText>( ) );
            Assert.Equal( Pixels, read.Screen );
            s.Complete( read, new TextRecognized( 12, false ) );
            Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        }
    }

    [Theory]
    [InlineData( TestKeys.Escape )]
    [InlineData( TestKeys.CtrlShiftX )]
    public void CancelingTextSelectionWhileTheUserFreezeArrivesDoesNotCancelIt( string end )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleFreeze );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s
            .Key( TestKeys.CtrlShiftX )
            .Key( end );

        Assert.Empty( s.Effects.OfType<CancelOperation>( ) );

        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        s.Command( CommandNames.ClearCanvas );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
    }

    [Fact]
    public void TextSelectionOpenedWhileTheUserFreezeArrivesBorrowsItWhenItCompletes( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleFreeze );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Key( TestKeys.CtrlShiftX );
        s
            .Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) )
            .Key( TestKeys.CtrlA );

        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( Pixels, Assert.Single( s.Effects.OfType<RecognizeText>( ) )
            .Screen );

        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Empty( s.Effects.OfType<CancelOperation>( ) );
    }

    [Fact]
    public void TogglingTheTextSelectorsOwnFreezeGoesLiveWithoutAnotherCapture( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Effects.Clear( );

        s.Command( CommandNames.ToggleFreeze );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.DoesNotContain( "text-region", s.Surfaces );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Fact]
    public void TheZoomMenuNamesWhatTheToggleDoesNextForAnyShowingFreeze( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var row = ZoomRow( s );
        Assert.Equal( "Freeze screen", Assert.IsType<WidgetVisual>( row.Payload )
            .Label );

        Assert.Null( Assert.IsType<WidgetVisual>( row.Payload )
            .Checked );

        var point = row.Bounds.Center;
        s
            .Press( point.X, point.Y )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        row = ZoomRow( s );
        Assert.Equal( "Go live", Assert.IsType<WidgetVisual>( row.Payload )
            .Label );

        Assert.Null( Assert.IsType<WidgetVisual>( row.Payload )
            .Checked );

        point = row.Bounds.Center;
        s
            .Press( point.X, point.Y )
            .Release( );

        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( "zoom" )]
    [InlineData( "blur" )]
    public void TogglingAnExistingFreezeGoesLiveWithoutCapturing( string source )
    {
        var s = Scenario.Start( );
        if ( source == "zoom" )
        {
            s.Command( CommandNames.ZoomIn );
        }
        else
        {
            s
                .Command( CommandNames.EnterRedactionMode )
                .Command( CommandNames.RedactionBlur )
                .Press( 100, 200 )
                .Move( 180, 260 )
                .Release( );
        }

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Effects.Clear( );
        s.Key( TestKeys.CtrlShiftF );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Single( s.Effects.OfType<ClearFrozenAsset>( ) );
        Assert.Equal( source == "blur" ? 1 : 0, s.Scene.Shapes.Length );
    }
}
