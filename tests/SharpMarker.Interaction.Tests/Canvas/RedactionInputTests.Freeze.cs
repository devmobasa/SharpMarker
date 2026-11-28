using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RedactionInputTests
{
    [Fact]
    public void FreezeQueuesRedactionsAndPreservesInkDrawnWhilePixelsArePending( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( )
            .Press( 350, 200 )
            .Move( 420, 270 )
            .Release( )
            .Command( CommandNames.EnterPenMode )
            .Press( 230, 400 )
            .Move( 320, 420 )
            .Release( );

        var ink = Assert.Single( s.Scene.Shapes );
        FinishFreeze( s );
        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( ink, s.Scene.Shapes[2] );
        Assert.Equal( 2, s
            .Scene.Shapes.OfType<RedactionShape>( )
            .Count( ) );

        Assert.Equal( 3, s.UndoCount );
    }

    [Fact]
    public void SensitiveDesktopEditsAreRefusedWhenCaptureIsDisabled( )
    {
        var s = Scenario
            .Start( new SharpMarker.Config.AppConfig { Capture = new( ) { Enabled = false } } )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Contains( "disabled", s.App.State.Notices.Text!, StringComparison.OrdinalIgnoreCase );
    }

    private static void FinishFreeze( Scenario s )
    {
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
    }

    /// <summary>
    /// A freeform polygon started while a blur waits for its pixels does not outlive the blur's arrival unseen: the page it was drafted on
    /// changed under it, so it ends, nothing holds the canvas, and the next click starts a polygon that shows.
    /// </summary>
    [Fact]
    public void AFreeformDraftOpenWhenABlurArrivesEndsRatherThanStayingUnseen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 500, 200 )
            .Release( );

        Assert.Contains( s.App.Build( ), IsPolygonDraft );

        FinishFreeze( s );

        Assert.Single( s.Scene.Shapes.OfType<RedactionShape>( ) );
        Assert.DoesNotContain( s.App.Build( ), IsPolygonDraft );
        Assert.True( s.App.Availability( CommandNames.SaveCanvasPng ).Available );

        s.Press( 600, 300 ).Release( );

        Assert.Contains( s.App.Build( ), IsPolygonDraft );
    }

    private static bool IsPolygonDraft( DisplayNode node ) => node.Key.Owner == "polygon-draft";

    [Fact]
    public void ABlurOnTheDesktopWaitsForPixelsHeldOnlyInMemoryAndUndoReturnsToTheLiveDesktop( )
    {
        var initial = Session.Create( );
        initial = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario
            .Start( session: initial )
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var id = new AssetId( new string( 'c', 64 ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( id, true ), new byte[] { 1 } ) );
        var shape = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( RedactionMode.Blur, shape.Mode );
        Assert.Equal( new Size2( 120, 80 ), shape.Area.Size );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.Equal( id, s.App.State.Viewport.Frozen?.Asset );
        Assert.Equal( id, Assert.Single( s.Effects.OfType<InstallFrozenAsset>( ) )
            .Asset );

        Assert.Empty( s.Session.Document.Assets );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Null( s.App.State.Viewport.Frozen );
        s.Command( CommandNames.Redo );
        Assert.Equal( shape, Assert.Single( s.Scene.Shapes ) );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void BlackOutDoesNotFreezeAndAnUnverifiedCaptureAddsSecure( )
    {
        var initial = Session.Create( );
        initial = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.BlackOut ) } };
        var black = Scenario
            .Start( session: initial )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        Assert.Equal( RedactionMode.BlackOut, Assert.IsType<RedactionShape>( Assert.Single( black.Scene.Shapes ) )
            .Mode );

        Assert.Empty( black.Effects.OfType<CaptureBackground>( ) );
        Assert.IsType<InheritBackground>( black.Scene.Background );
        var sensitive = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var request = Assert.Single( sensitive.Effects.OfType<CaptureBackground>( ) );
        sensitive.Complete( request, new FrozenCaptured( sensitive.Scene.Id, new( new( new string( 'f', 64 ) ), false ), new byte[] { 1 } ) );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( sensitive.Scene.Shapes ) )
            .Mode );

        Assert.IsType<InheritBackground>( sensitive.Scene.Background );
        Assert.Equal( 1, sensitive.UndoCount );
    }

    [Fact]
    public void ToolChoicesReachTheDrawnGeometryAndSanitizedCopyNeverAdoptsItsResult( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionPixelate )
            .Command( CommandNames.RedactionEllipse )
            .Press( 200, 200 )
            .Move( 300, 270 )
            .Release( );

        var shape = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( RedactionMode.Pixelate, shape.Mode );
        Assert.Equal( RedactionAreaKind.Ellipse, shape.Area.Kind );
        s.App.ConfigureSessions( new( "Source", FileOperationsAvailable: true ) );
        s
            .Command( CommandNames.SaveSanitizedCopy )
            .Text( "Shareable" )
            .Key( TestKeys.Enter );

        var effect = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Sanitized, effect.Action );
        Assert.Same( s.App.State.Session, effect.Snapshot );
        Assert.Equal( s.App.State.Viewport.Size, effect.Canvas );
        var source = s.App.State.Session;
        s.Complete( effect, new SessionFileResolved( Session.Create( ), false, true, "Copy saved; original retained" ) );
        Assert.Same( source, s.App.State.Session );
    }

    [Fact]
    public void ABoardRedactionUsesTheChosenToolDefaultsWithoutCapturing( )
    {
        var initial = Session.Create( );
        initial = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction } };
        var s = Scenario
            .Start( session: initial )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }
}
