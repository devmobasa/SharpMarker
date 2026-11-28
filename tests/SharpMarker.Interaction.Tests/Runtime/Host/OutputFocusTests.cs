using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class OutputFocusTests
{
    [Theory]
    [InlineData( "focus_next_output", "app.focus-next-output", "Ctrl+Alt+Shift+ArrowRight", true )]
    [InlineData( "focus_prev_output", "app.focus-prev-output", "Ctrl+Alt+Shift+ArrowLeft", false )]
    public void MonitorKeysAreDiscoverableAndRunOncePerPress( string name, string id, string chord, bool next )
    {
        var s = Ready( );
        var command = s.App.Commands.Get( name );
        Assert.Equal( id, command.Id.Value );
        foreach ( var alias in new[] { "monitor", "display", "screen", "output" } )
        {
            Assert.Contains( command, s.App.Commands.Search( alias ) );
        }

        Assert.Contains( command, s.App.Commands.Help( ) );
        Assert.Empty( s.App.Commands.BindingIssues );
        Assert.Equal( chord, Assert.Single( command.Specification.DefaultBindings ) );
        s.Key( chord ).Key( chord, repeat: true );
        Assert.Equal( next, Assert.Single( s.Effects.OfType<FocusOutput>( ) ).Next );

        foreach ( var controlArrows in new[] { false, true } )
        {
            var pageKeys = PageNavigationKeys.Previous( controlArrows ).AddRange( PageNavigationKeys.Next( controlArrows ) );
            KeyChordParser.TryParse( chord, out var parsed, out _ );
            Assert.DoesNotContain( pageKeys, key => KeyChordParser.TryParse( key, out var page, out _ ) && page.Chord == parsed.Chord );
        }
    }

    [Theory]
    [InlineData( false, 2, true, "Moving between monitors is disabled in Settings" )]
    [InlineData( true, 1, true, "No other monitor is connected" )]
    [InlineData( true, 0, true, "No other monitor is connected" )]
    [InlineData( true, 2, false, "Moving between monitors needs a layer-shell or fullscreen overlay" )]
    public void RefusalsKeepTheDrawingGestureAndExplainTheReason( bool enabled, int count, bool supported, string notice )
    {
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { MultiMonitor = enabled } } );
        s.App.ConfigureOutputs( "DP-1", count, supported );
        s.Press( 300, 300 ).Move( 340, 310 );
        var session = s.Session;
        var captured = s.App.Router.Captured;
        s.Key( "Ctrl+Alt+Shift+Right" );
        Assert.Empty( s.Effects.OfType<FocusOutput>( ) );
        Assert.Same( session, s.Session );
        Assert.True( s.App.State.HasPreview );
        Assert.Equal( captured, s.App.Router.Captured );
        Assert.Contains( notice, s.DisplayText( ), StringComparison.Ordinal );
        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( OperationSlot.Capture )]
    [InlineData( OperationSlot.Export )]
    [InlineData( OperationSlot.Review )]
    [InlineData( OperationSlot.Import )]
    [InlineData( OperationSlot.ZoomFreeze )]
    [InlineData( OperationSlot.RedactionFreeze )]
    [InlineData( OperationSlot.Configurator )]
    [InlineData( OperationSlot.SessionFile )]
    [InlineData( OperationSlot.ColorSample )]
    [InlineData( OperationSlot.ShapeClipboard )]
    [InlineData( OperationSlot.TextRecognition )]
    public void OutputSpecificAndForegroundOperationsRefuseWithoutCancelingTheirOwner( OperationSlot slot )
    {
        var s = Ready( );
        var operation = s.App.State.Operations.Admit( slot, UiText.English.Operations );
        s.Command( CommandNames.FocusNextOutput );
        Assert.Empty( s.Effects.OfType<FocusOutput>( ) );
        Assert.Empty( s.Effects.OfType<CancelOperation>( ) );
        Assert.True( s.App.State.Operations.IsBusy( slot ) );
        Assert.Equal( "Finish the current operation before moving to another monitor", Status( s ).Notice );
        Assert.True( operation.Accepted );
    }

    [Fact]
    public void ZoomAndFrozenPixelsMustEndBeforeMovingEvenOnAnOpaqueBoard( )
    {
        var s = Ready( );
        s.Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.ZoomIn ).Command( CommandNames.FocusNextOutput );
        Assert.Empty( s.Effects.OfType<FocusOutput>( ) );
        Assert.Equal( "Go live and reset zoom before moving to another monitor", Status( s ).Notice );
        s.Command( CommandNames.ResetZoom ).Command( CommandNames.ReturnToTransparent ).Command( CommandNames.ToggleFreeze );
        var freeze = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( freeze, new FrozenCaptured( s.Scene.Id, new( new AssetId( new string( 'b', 64 ) ), true ), new byte[] { 1 } ) );
        s.Command( CommandNames.FocusPrevOutput );
        Assert.Empty( s.Effects.OfType<FocusOutput>( ) );
        Assert.NotNull( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void ReviewRefusesAndStaysOpen( )
    {
        var s = Ready( );
        s.Command( CommandNames.ReviewCanvasPng );
        var preparation = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        s.Key( "Ctrl+Alt+Shift+Right" );
        Assert.Empty( s.Effects.OfType<FocusOutput>( ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Equal( "Close review before moving to another monitor", s.App.State.Notices.Text );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Close review before moving to another monitor" } );
    }

    [Fact]
    public void ADaemonMoveDuringReviewGetsTheSameRefusalAsItsKey( )
    {
        var s = Ready( );
        s.Command( CommandNames.ReviewCanvasPng );
        var preparation = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        var moved = s.App.ExecuteShortcut( CommandNames.FocusNextOutput );
        Assert.Empty( moved.Effects.OfType<FocusOutput>( ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Equal( "Close review before moving to another monitor", s.App.State.Notices.Text );

        // Other commands stop at review, as their keys do.
        s.App.ExecuteShortcut( CommandNames.EnterRectangleMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( "Close review first", s.App.State.Notices.Text );
    }

    [Fact]
    public void AdmittedMovesCancelUnfinishedDrawingButKeepTypedTextAndClosePanels( )
    {
        var s = Ready( );
        s.Press( 300, 300 ).Move( 340, 320 ).Command( CommandNames.FocusNextOutput );
        Assert.Single( s.Effects.OfType<FocusOutput>( ) );
        s.App.PrepareOutputMove( );
        Assert.Empty( s.Scene.Shapes );
        Assert.Null( s.App.Router.Captured );
        s.Release( ).Command( CommandNames.EnterTextMode ).Press( 300, 300 ).Release( ).Text( "Keep this text" );
        s.App.PrepareOutputMove( );
        Assert.Null( s.App.Router.TextInput );
        Assert.Single( s.Scene.Shapes );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.Redo ).Command( CommandNames.ToggleHelp );
        s.App.PrepareOutputMove( );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void TheOutputHasItsOwnClickableSegmentAndItsSettingsApplyLive( )
    {
        var s = Ready( );
        var output = Assert.Single( Status( s ).Parts, part => part.Segment.Action == StatusAction.ActiveOutput );
        Assert.Equal( "DP-1", output.Segment.Label );
        s.Press( output.Hit.Center.X, output.Hit.Center.Y ).Release( );
        Assert.True( Assert.Single( s.Effects.OfType<FocusOutput>( ) ).Next );
        s.App.ConfigureOutputs( "DP-1", 1 );
        Assert.DoesNotContain( Status( s ).Segments, segment => segment.Action == StatusAction.ActiveOutput );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowActiveOutputAlways = true } } );
        Assert.Contains( Status( s ).Segments, segment => segment.Action == StatusAction.ActiveOutput );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { MultiMonitor = false, ShowActiveOutput = false } } );
        Assert.DoesNotContain( Status( s ).Segments, segment => segment.Action == StatusAction.ActiveOutput );
        s.App.ConfigureOutputs( "HDMI-A-1", 2 );
        s.Command( CommandNames.FocusNextOutput );
        Assert.Contains( "Moving between monitors is disabled in Settings", s.DisplayText( ), StringComparison.Ordinal );
    }

    private static Scenario Ready( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2 );

        return s;
    }

    private static StatusVisual Status( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .Single( );
}
