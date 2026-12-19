using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CheckpointInteractionTests
{
    [Fact]
    public void RecoveryNoticeSurvivesOrdinaryNoticesAndOnlyAnExplicitButtonDismissesAllCopies( )
    {
        var app = new InteractionController( new( ), TimeProvider.System, new TestTextLayout( ), new( 800, 600 ) );
        app.ShowRecoveryNotice( 3 );
        app.Tell( "Different notice" );
        app.Handle( new Tick( long.MaxValue ) );
        var node = Assert.Single( app
            .Build( )
            .Where( node => node.Key.Owner == "recoveries:dismiss" ) );

        Assert.Equal( "Dismiss all", (( WidgetVisual ) node.Payload).Label );
        Assert.Contains( app.Build( ), node => node.Payload is WidgetVisual visual && visual.Label.Contains( "3", StringComparison.Ordinal ) );
        Assert.DoesNotContain( app.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.None ) )
            .Effects, effect => effect is DismissRecoveries );

        app.Handle( new PointerButton( 1, node.Bounds.Center, MouseButton.Left, true, Modifiers.None ) );
        var released = app.Handle( new PointerButton( 2, node.Bounds.Center, MouseButton.Left, false, Modifiers.None ) );
        Assert.Contains( released.Effects, effect => effect is DismissRecoveries );
        Assert.DoesNotContain( app.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
    }

    [Fact]
    public void RecoveryDismissReleaseOutsideClearsThePressedState( )
    {
        var app = new InteractionController( new( ), TimeProvider.System, new TestTextLayout( ), new( 800, 600 ) );
        app.ShowRecoveryNotice( 2 );
        var node = Assert.Single( app
            .Build( )
            .Where( node => node.Key.Owner == "recoveries:dismiss" ) );

        app.Handle( new PointerButton( 1, node.Bounds.Center, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, new( 700, 20 ), MouseButton.Left, false, Modifiers.None ) );
        var released = Assert.Single( app
            .Build( )
            .Where( node => node.Key.Owner == "recoveries:dismiss" ) );

        Assert.False( (( WidgetVisual ) released.Payload).Pressed );
    }

    [Fact]
    public void FailedResizeCommitClearsPreviewAndLeavesTheSavedSceneEditable( )
    {
        var layout = new FailingLayout( );
        var session = Session.Create( );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 300 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Text = "resize",
            TextStyle = new( "Sans", 20 )
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }] } };
        var app = new InteractionController( new( ), TimeProvider.System, layout, new( 800, 600 ), session );
        var failures = new List<Exception>( );
        app.EditFailed += failures.Add;
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        var grip = app
            .Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        var end = new Point2( grip.X + 30, grip.Y + 20 );
        app.Handle( new PointerButton( 0, grip, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 1, end, PointerButtons.Left, Modifiers.None ) );
        layout.Fail = true;
        app.Handle( new PointerButton( 2, end, MouseButton.Left, false, Modifiers.None ) );
        Assert.Contains( "frozen text resolve", Assert.Single( failures )
            .Message );

        Assert.False( app.HasGesture );
        Assert.Equal( shape, Assert.Single( app.State.Scene.Shapes ) );
        Assert.Contains( "could not", app.State.Notices.Text );
        layout.Fail = false;
        Assert.True( app.Availability( CommandNames.SaveSession )
            .Available );
    }

    private sealed class FailingLayout : ITextLayoutEngine
    {
        internal bool Fail { get; set; }

        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) => Fail
            ? throw new InvalidOperationException( "failed frozen text resolve" )
            : new TestTextLayout( ).Layout( text, style, wrapWidth );
    }

    [Fact]
    public void EyedropperKeepsCrosshairOverCanvasAndToolbarMotion( )
    {
        var scenario = Scenario.Start( );
        scenario.App.OpenColorPicker( );
        scenario.App.BeginEyedropper( );
        scenario.Move( 300, 300 );
        Assert.Equal( "crosshair", scenario
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );

        scenario.Move( 20, 20 );
        Assert.Equal( "crosshair", scenario
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );
    }

    [Fact]
    public void UnavailableStylePersistenceRefusesBeforeChangingPresets( )
    {
        var scenario = Scenario.Start( );
        var before = scenario.App.State.StyleLibrary.Presets;
        scenario.App.ConfigureStyleLibrary( false );
        scenario.Command( CommandNames.SaveStylePreset, "Unsaved" );
        Assert.Equal( before, scenario.App.State.StyleLibrary.Presets );
        Assert.DoesNotContain( scenario.Effects, effect => effect is SaveStyleLibrary );
        Assert.DoesNotContain( "Saved", scenario.App.State.Notices.Text ?? "" );
    }

    [Fact]
    public void ShutdownCommitsTextEvenWhenNormalExitIsRefused( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "still typing" );

        Assert.False( scenario.App.Availability( CommandNames.Exit )
            .Available );

        scenario.App.PrepareShutdown( );
        Assert.Equal( "still typing", Assert.IsType<TextShape>( Assert.Single( scenario.Scene.Shapes ) )
            .Text );

        Assert.Null( scenario.App.Router.TextInput );
    }

    [Fact]
    public void ExplicitModeOpensItsBoardOnceWithoutTouchingTheRestoredHistory( )
    {
        var restored = Session.Create( );
        var scenario = Scenario.Start( session: restored );
        scenario.App.ApplyStart( "whiteboard" );
        Assert.Equal( BoardId.Whiteboard, scenario.Scene.Board );
        var page = scenario.Scene;
        scenario.App.ApplyStart( "whiteboard" );
        Assert.Same( page, Assert.Single( scenario.Session.Document.PagesOf( BoardId.Whiteboard ) ) );
        Assert.Empty( scenario.Session.Histories[page.Id].Undo );
        Assert.Empty( scenario.Session.Histories[restored.Document.ActiveScene].Undo );
    }

    [Fact]
    public void PointerLeaveCancelsHeldCaptureAndReentryCannotCommitIt( )
    {
        var scenario = Scenario
            .Start( )
            .Press( 300, 300 )
            .Move( 330, 330 );

        scenario.Send( new PointerLeft( 1 ) );
        Assert.Null( scenario.App.Router.Captured );
        scenario
            .Move( 400, 400 )
            .Release( );

        Assert.Empty( scenario.Scene.Shapes );
    }

    [Fact]
    public void FractionalPaletteScrollAccumulatesAndHorizontalScrollDoesNotMoveRows( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette );

        string FirstRow( ) => scenario
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .Key.Local.ToString( );

        var first = FirstRow( );
        for ( var index = 0; index < 4; index++ )
        {
            scenario.Send( new Scrolled( index, new( 300, 250 ), ScrollAxis.Vertical, -.25f, ScrollSource.Finger, Modifiers.None ) );
        }

        Assert.NotEqual( first, FirstRow( ) );
        var moved = FirstRow( );
        scenario.Send( new Scrolled( 5, new( 300, 250 ), ScrollAxis.Horizontal, -4, ScrollSource.Finger, Modifiers.None ) );
        Assert.Equal( moved, FirstRow( ) );
    }

    [Fact]
    public void ToolbarGripAndTextEditorPublishTheirHoverCursor( )
    {
        var scenario = Scenario.Start( );
        var grip = scenario
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        scenario.Move( grip.X, grip.Y );
        Assert.Contains( scenario.Effects, effect => effect is SetCursor { Shape: "move" } );
        scenario
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Move( 300, 300 );

        Assert.IsType<SetCursor>( scenario.Effects.Last( ) );
        Assert.Equal( "text", (( SetCursor ) scenario.Effects.Last( )).Shape );
    }

    [Fact]
    public void UnrelatedConfigReloadPreservesAuthoredTools( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.IncreaseFontSize );

        var before = scenario.Session.Tools;
        scenario.App.ApplyConfiguration( scenario.App.State.Config with { Overlay = scenario.App.State.Config.Overlay with { ShowStatusBar = false } } );
        Assert.Equal( before, scenario.Session.Tools );
    }
}
