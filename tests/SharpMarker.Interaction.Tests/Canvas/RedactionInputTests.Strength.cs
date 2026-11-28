using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RedactionInputTests
{
    [Fact]
    public void TheWheelAndThicknessKeysAdjustRedactionStrengthAndTheStatusBarShowsIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode );

        var width = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        Assert.Contains( "Redaction · Strength 12", Status( s ) );

        s
            .Move( 400, 300 )
            .Scroll( 2 );

        Assert.Equal( 14, s.Session.Tools.Redaction.Strength );
        s
            .Command( CommandNames.DecreaseThickness )
            .Command( CommandNames.DecreaseThickness )
            .Command( CommandNames.DecreaseThickness );

        Assert.Equal( 11, s.Session.Tools.Redaction.Strength );
        Assert.Contains( "Redaction · Strength 11", Status( s ) );
        Assert.Equal( width, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s.Scroll( 100 );
        Assert.Equal( 50, s.Session.Tools.Redaction.Strength );
        s
            .Scroll( -100 )
            .Command( CommandNames.DecreaseThickness );

        Assert.Equal( 1, s.Session.Tools.Redaction.Strength );

        var text = s.Session.Tools.Text.Size;
        s.Scroll( 1, Modifiers.Shift );
        Assert.True( s.Session.Tools.Text.Size > text );
        Assert.Equal( 1, s.Session.Tools.Redaction.Strength );
    }

    private static string Status( Scenario s ) => (( StatusVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.Status )
        .Payload).Text;

    [Fact]
    public void CompletingOneScenesFreezeAddsAnotherScenesQueuedRedactionAsSecure( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var first = s.Scene.Id;
        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 220, 200 )
            .Move( 320, 260 )
            .Release( );

        var second = s.Scene.Id;
        s
            .Command( CommandNames.EnterPenMode )
            .Press( 250, 400 )
            .Move( 350, 420 )
            .Release( );

        var ink = Assert.Single( s.Scene.Shapes );
        s.Command( CommandNames.PreviousScene );
        Assert.Equal( first, s.Scene.Id );
        FinishFreeze( s );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.NotNull( s.App.State.Viewport.Frozen );
        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Mode );

        var other = s.Session.Document.Scenes.Single( scene => scene.Id == second );
        Assert.IsType<InheritBackground>( other.Background );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( other.Shapes[0] )
            .Mode );

        Assert.Equal( ink, other.Shapes[1] );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
    }

    [Theory]
    [InlineData( "launch", true )]
    [InlineData( "launch", false )]
    [InlineData( "key", true )]
    [InlineData( "key", false )]
    public void ABlurredBoardStaysOnItsBoardAndTheDesktopShowsWithoutAFreeze( string how, bool captureEnabled )
    {
        var s = Scenario
            .Start( new SharpMarker.Config.AppConfig { Capture = new( ) { Enabled = captureEnabled } } )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var board = s.Scene;
        if ( how == "launch" )
        {
            s.Effects.AddRange( s.App.ApplyStart( "overlay" )
                .Effects );
        }
        else
        {
            s.Command( CommandNames.ReturnToTransparent );
        }

        // The live desktop is a board of its own: the blur stays on the whiteboard's page, and nothing freezes.
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Empty( s.Scene.Shapes );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Same( board, s.Session.Document.Scenes.Single( page => page.Id == board.Id ) );
        s.Command( CommandNames.ToggleWhiteboard );
        Assert.Same( board, s.Scene );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void UnchangedBlurOnARestoredTransparentSceneDoesNotFreezeOrRefuseLaterInk( bool captureEnabled )
    {
        var board = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        // As if saved and opened again: the blurred page on the live desktop, with no freeze and no history.
        var session = (board.Session with { Histories = board.Session.Histories.SetItem( board.Scene.Id, SceneHistory.Empty ) }).WithPages( [
            board.Scene with { Board = BoardId.Overlay, Background = new InheritBackground( ) }
        ] );

        var s = Scenario
            .Start( new SharpMarker.Config.AppConfig { Capture = new( ) { Enabled = captureEnabled } }, session )
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 400 )
            .Move( 300, 450 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.IsType<StrokeShape>( s.Scene.Shapes[1] );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Fact]
    public void AFailedFreezeAfterSceneSwitchAddsSecureOnlyToItsOriginalScene( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var original = s.Scene.Id;
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Command( CommandNames.NewScene );
        var active = s.Scene.Id;
        Assert.NotEqual( original, active );
        s.Complete( capture, new OperationFailure( "Capture failed" ) );
        Assert.Equal( active, s.Scene.Id );
        Assert.Empty( s.Scene.Shapes );
        var source = s.Session.Document.Scenes.Single( scene => scene.Id == original );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( source.Shapes ) )
            .Mode );
    }

    [Theory]
    [InlineData( "expiry" )]
    [InlineData( "failure" )]
    [InlineData( "escape" )]
    [InlineData( "hide" )]
    [InlineData( "shutdown" )]
    public void InterruptedFreezeAddsSecureAtItsOriginalOrderAndNeverReplaysTheQueue( string interruption )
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
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        switch ( interruption )
        {
            case "expiry":
                s.Advance( 4001 );

                break;
            case "failure":
                s.Complete( capture, new OperationFailure( "Capture failed" ) );

                break;
            case "escape":
                s.Key( TestKeys.Escape );

                break;
            case "hide":
                s.Effects.AddRange( s.App.Suspend( )
                    .Effects );

                break;
            case "shutdown":
                s.Effects.AddRange( s.App.PrepareShutdown( )
                    .Effects );

                break;
        }

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( s.Scene.Shapes[0] )
            .Mode );

        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( s.Scene.Shapes[1] )
            .Mode );

        Assert.Equal( ink, s.Scene.Shapes[2] );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.Equal( interruption is "escape" or "hide" or "shutdown" ? "Redaction added as Secure" : "Desktop freeze failed; redaction added as Secure",
            s.App.State.Notices.Text );

        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
        s
            .Command( CommandNames.EnterRedactionMode )
            .Press( 450, 200 )
            .Move( 520, 270 )
            .Release( );

        var next = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        s.Complete( next, new OperationFailure( "Again" ) );
        Assert.Equal( 4, s.Scene.Shapes.Length );
        Assert.Equal( 4, s
            .Scene.Shapes.Select( shape => shape.Id )
            .Distinct( )
            .Count( ) );
    }

    [Theory]
    [InlineData( CommandNames.RedactionSecure, RedactionMode.Secure )]
    [InlineData( CommandNames.RedactionBlackout, RedactionMode.BlackOut )]
    public void FixedOpaqueModesNeedNoCaptureEvenWhenDesktopCaptureIsDisabled( string command, RedactionMode mode )
    {
        var s = Scenario
            .Start( new SharpMarker.Config.AppConfig { Capture = new( ) { Enabled = false } } )
            .Command( CommandNames.EnterRedactionMode )
            .Command( command )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        Assert.Equal( mode, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Mode );

        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( "redaction_secure", RedactionMode.Secure, "redaction_rectangle", RedactionAreaKind.Rectangle )]
    [InlineData( CommandNames.RedactionSecure, RedactionMode.Secure, CommandNames.RedactionEllipse, RedactionAreaKind.Ellipse )]
    [InlineData( CommandNames.RedactionBlackout, RedactionMode.BlackOut, CommandNames.RedactionRectangle, RedactionAreaKind.Rectangle )]
    [InlineData( CommandNames.RedactionBlackout, RedactionMode.BlackOut, CommandNames.RedactionEllipse, RedactionAreaKind.Ellipse )]
    [InlineData( CommandNames.RedactionBlur, RedactionMode.Blur, CommandNames.RedactionRectangle, RedactionAreaKind.Rectangle )]
    [InlineData( CommandNames.RedactionBlur, RedactionMode.Blur, CommandNames.RedactionEllipse, RedactionAreaKind.Ellipse )]
    [InlineData( CommandNames.RedactionPixelate, RedactionMode.Pixelate, CommandNames.RedactionRectangle, RedactionAreaKind.Rectangle )]
    [InlineData( CommandNames.RedactionPixelate, RedactionMode.Pixelate, CommandNames.RedactionEllipse, RedactionAreaKind.Ellipse )]
    public void EveryRedactionModeAndAreaCommandSelectsItsDocumentGeometry( string modeCommand, RedactionMode mode, string areaCommand, RedactionAreaKind area )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Command( modeCommand )
            .Command( areaCommand );

        var before = s.UndoCount;
        s
            .Press( 200, 200 )
            .Move( 320, 290 )
            .Release( );

        var shape = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( mode, shape.Mode );
        Assert.Equal( area, shape.Area.Kind );
        Assert.Equal( new Size2( 120, 90 ), shape.Area.Size );
        Assert.Equal( before + 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
    }

    [Theory]
    [InlineData( CommandNames.RedactionBlur, false )]
    [InlineData( CommandNames.RedactionPixelate, false )]
    [InlineData( CommandNames.RedactionBlur, true )]
    public void ChangingAnExistingBlackOutToABlurFreezesTheDesktopFirstAndUndoReturnsToTheLiveDesktop( string command, bool properties )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlackout )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var original = Assert.Single( s.Scene.Shapes );
        if ( properties )
        {
            var edit = s.App.BeginStyleEdit( )!;
            Assert.True( edit.Preview( "redactionMode", new PropertyValue.Choice( DrawingChoices.Values.Blur ) ) );
            s.Effects.AddRange( edit.Commit( )
                .Effects );
        }
        else
        {
            s.Command( command );
        }

        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        FinishFreeze( s );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.NotNull( s.App.State.Viewport.Frozen );
        Assert.NotEqual( original, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 2, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void SensitivePasteFreezesAndUndoRemovesThePasteAndTheFreezeTogether( )
    {
        var board = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var s = Scenario
            .Start( )
            .Command( CommandNames.PasteShapes );

        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( paste, new PastedShapes( s.Scene.Id, board.Scene.Shapes, [], "redaction" ) );
        Assert.Empty( s.Scene.Shapes );
        FinishFreeze( s );
        Assert.Single( s.Scene.Shapes );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.NotNull( s.App.State.Viewport.Frozen );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Null( s.App.State.Viewport.Frozen );
    }
}
