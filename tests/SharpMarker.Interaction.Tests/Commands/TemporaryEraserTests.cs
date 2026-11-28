using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TemporaryEraserTests
{
    [Theory]
    [InlineData( CommandNames.EnterPenMode, Tool.Pen, false, PresentationMode.None )]
    [InlineData( CommandNames.EnterStickyNoteMode, Tool.Text, true, PresentationMode.None )]
    [InlineData( CommandNames.EnterHighlighterMode, Tool.Highlighter, false, PresentationMode.None )]
    [InlineData( CommandNames.EnterSelectMode, Tool.Select, false, PresentationMode.None )]
    [InlineData( CommandNames.ToggleLaserPointer, Tool.Pen, false, PresentationMode.Laser )]
    [InlineData( CommandNames.ToggleSpotlight, Tool.Pen, false, PresentationMode.Spotlight )]
    public void SecondaryButtonTemporarilyErasesAndRestoresTheCompleteMode( string mode, Tool tool, bool note, PresentationMode presentation )
    {
        var app = Create( );
        app.Execute( mode );
        Barrel( app, true );
        Assert.Equal( Tool.Eraser, Current( app ) );
        Assert.False( app.State.StickyNoteArmed );
        Assert.Equal( PresentationMode.None, app.PresentationMode );
        Barrel( app, false );
        Assert.Equal( tool, Current( app ) );
        Assert.Equal( note, app.State.StickyNoteArmed );
        Assert.Equal( presentation, app.PresentationMode );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void IndependentKeyAndEraserEndRestoreOnlyAfterBothEndInEitherOrder( bool keyFirst )
    {
        var app = Create( keyboard: true );
        Key( app, true );
        Near( app, 42, true );
        if ( keyFirst )
        {
            Key( app, false );
        }
        else
        {
            Near( app, 42, false );
        }

        Assert.Equal( Tool.Eraser, Current( app ) );
        if ( keyFirst )
        {
            Near( app, 42, false );
        }
        else
        {
            Key( app, false );
        }

        Assert.Equal( Tool.Pen, Current( app ) );
    }

    [Fact]
    public void TwoNearErasersKeepTheirOwnHoldersAndAutoEraserAppliesOnTheNextProximity( )
    {
        var app = Create( );
        Near( app, 42, true );
        Near( app, 43, true );
        Near( app, 42, false );
        Assert.Equal( Tool.Eraser, Current( app ) );
        app.ApplyConfiguration( app.State.Config with { Tablet = app.State.Config.Tablet with { AutoEraser = false } } );
        Assert.Equal( Tool.Eraser, Current( app ) );
        Near( app, 43, false );
        Assert.Equal( Tool.Pen, Current( app ) );
        Near( app, 42, true );
        Assert.Equal( Tool.Pen, Current( app ) );
    }

    [Fact]
    public void AHoldDuringInkWaitsAndAReleaseDuringErasingWaitsForTheStrokeToFinish( )
    {
        var app = Create( );
        app.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 200, 200 ), PointerButtons.Left, Modifiers.None ) );
        Barrel( app, true );
        Assert.Equal( Tool.Pen, Current( app ) );
        Assert.True( app.State.HasPreview );
        app.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( app.State.Scene.Shapes );
        Assert.Equal( Tool.Eraser, Current( app ) );

        app.Handle( new PointerButton( 0, new( 150, 190 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 150, 210 ), PointerButtons.Left, Modifiers.None ) );
        Barrel( app, false );
        Assert.Equal( Tool.Eraser, Current( app ) );
        Assert.True( app.State.HasPreview );
        app.Handle( new PointerButton( 0, new( 150, 210 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( Tool.Pen, Current( app ) );
        Assert.Empty( app.State.Scene.Shapes );
        Assert.Equal( 2, app.State.Session.Histories[app.State.Scene.Id].Undo.Length );
        app.Execute( CommandNames.Undo );
        Assert.Single( app.State.Scene.Shapes );
    }

    [Theory]
    [InlineData( "focus" )]
    [InlineData( "proximity" )]
    [InlineData( "modal" )]
    public void LostBarrelReleasesRestoreEvenWhenASurfaceCouldSwallowCleanup( string loss )
    {
        var app = Create( );
        app.Execute( CommandNames.EnterStickyNoteMode );
        Barrel( app, true );
        if ( loss == "modal" )
        {
            app.Execute( CommandNames.ToggleHelp );
            Barrel( app, false );
        }
        else
        {
            app.Handle( loss switch
            {
                "focus" => new FocusChanged( 0, true, true, false ),
                _ => new StylusProximity( 0, BarrelTool, false, false )
            } );
        }

        Assert.Equal( Tool.Text, Current( app ) );
        Assert.True( app.State.StickyNoteArmed );
        Near( app, 43, true );
        Near( app, 43, false );
        Assert.Equal( Tool.Text, Current( app ) );
    }

    [Fact]
    public void AReleasedPendingHoldNeverInterruptsTheOriginalStroke( )
    {
        var app = Create( );
        app.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.Left, true, Modifiers.None ) );
        Barrel( app, true );
        Barrel( app, false );
        app.Handle( new PointerMoved( 0, new( 200, 200 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.Left, false, Modifiers.None ) );

        Assert.Equal( Tool.Pen, Current( app ) );
        Assert.Single( app.State.Scene.Shapes );
    }

    [Theory]
    [InlineData( CommandNames.EnterObjectEraserMode )]
    [InlineData( CommandNames.EraserModePixel )]
    [InlineData( CommandNames.EraserModeObject )]
    public void ExplicitlyChoosingTheAlreadyActiveEraserCancelsRestoration( string command )
    {
        var app = Create( );
        Barrel( app, true );
        app.Execute( command );
        Barrel( app, false );

        Assert.Equal( Tool.Eraser, Current( app ) );
    }

    [Fact]
    public void AChoiceSuppressesAllCurrentHoldersButANewHoldCanStartLater( )
    {
        var app = Create( keyboard: true );
        Key( app, true );
        Near( app, 42, true );
        app.Execute( CommandNames.EnterHighlighterMode );
        Key( app, false );
        Near( app, 42, false );
        Assert.Equal( Tool.Highlighter, Current( app ) );
        Near( app, 42, true );
        Assert.Equal( Tool.Eraser, Current( app ) );
        Near( app, 42, false );
        Assert.Equal( Tool.Highlighter, Current( app ) );
    }

    [Fact]
    public void PresetsRecoverTheRealToolBeforeRememberingTheirPreviousSettings( )
    {
        var app = Create( );
        var preset = app.State.StyleLibrary.Presets[0];
        Barrel( app, true );
        app.Execute( CommandNames.ChooseStylePreset, preset.Id );
        Assert.Equal( Tool.Pen, Current( app ) );
        Barrel( app, false );
        app.Execute( CommandNames.ChooseStylePreset, preset.Id );
        Assert.Equal( Tool.Pen, Current( app ) );
        app.Execute( PresetSlotCommands.Save( 1 ) );
        Barrel( app, true );
        app.Execute( PresetSlotCommands.Apply( 1 ) );
        Barrel( app, false );
        Assert.Equal( Tool.Pen, Current( app ) );
    }

    [Fact]
    public void WidthEditsSurviveRestorationAndAnUnkeyedCommandChoosesTheEraser( )
    {
        var app = Create( );
        Barrel( app, true );
        app.Execute( CommandNames.SetDrawingThickness, 20f );
        var color = new Rgba( 10, 20, 30 );
        app.Execute( CommandNames.SetDrawingColor, color );
        var changed = app.State.Session.Tools;
        Assert.Equal( color, changed.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( 20, changed.StyleFor( Tool.Eraser ).Width );
        Barrel( app, false );
        Assert.Equal( changed with { CurrentTool = Tool.Pen }, app.State.Session.Tools );
        app.Execute( CommandNames.HoldEraser );
        Assert.Equal( Tool.Eraser, Current( app ) );
        app.Handle( new PointerLeft( 0 ) );
        Assert.Equal( Tool.Eraser, Current( app ) );
    }

    /// <summary>The pointer leaving or the mouse going away forgets only the mouse's own holds: a key, a barrel and a near eraser end still erase.</summary>
    [Theory]
    [InlineData( "key", false )]
    [InlineData( "key", true )]
    [InlineData( "barrel", false )]
    [InlineData( "barrel", true )]
    [InlineData( "eraser end", false )]
    [InlineData( "eraser end", true )]
    public void TheMouseGoingAwayKeepsEveryOtherHolder( string holder, bool lost )
    {
        var app = Create( keyboard: holder == "key" );
        Hold( app, holder, true );
        Assert.Equal( Tool.Eraser, Current( app ) );
        InputEvent loss = lost ? new MouseShortcutsLost( 0 ) : new PointerLeft( 0 );
        app.Handle( loss );
        Assert.Equal( Tool.Eraser, Current( app ) );

        Hold( app, holder, false );
        Assert.Equal( Tool.Pen, Current( app ) );
    }

    /// <summary>A hold on a mouse button ends with the mouse, restoring the whole mode it replaced.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheMouseGoingAwayEndsItsButtonsHold( bool lost )
    {
        var app = Create( mouse: true );
        app.Execute( CommandNames.EnterStickyNoteMode );
        app.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.Back, true, Modifiers.None ) );
        Assert.Equal( Tool.Eraser, Current( app ) );

        InputEvent loss = lost ? new MouseShortcutsLost( 0 ) : new PointerLeft( 0 );
        app.Handle( loss );
        Assert.Equal( Tool.Text, Current( app ) );
        Assert.True( app.State.StickyNoteArmed );
    }

    internal static InteractionController Create( bool keyboard = false, bool mouse = false )
    {
        var keys = new List<string>( );
        if ( keyboard )
        {
            keys.Add( "F12" );
        }

        if ( mouse )
        {
            keys.Add( "MouseBack" );
        }

        var config = new AppConfig( );
        if ( keys.Count > 0 )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.hold-eraser" ), [.. keys] ) };
        }

        return new( config, new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
    }

    internal static Tool Current( InteractionController app ) => app.State.Session.Tools.CurrentTool;

    internal static void Barrel( InteractionController app, bool pressed ) =>
        app.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.StylusSecondary, pressed, Modifiers.None ) { StylusTool = BarrelTool } );

    internal static void Near( InteractionController app, long tool, bool near ) => app.Handle( new StylusProximity( 0, tool, near, true ) );

    private static void Key( InteractionController app, bool pressed ) => app.Handle( new KeyEvent( 0, KeyCode.F12, "", pressed, false, Modifiers.None ) );

    private static void Hold( InteractionController app, string holder, bool held )
    {
        switch ( holder )
        {
            case "key":
                Key( app, held );

                break;
            case "barrel":
                Barrel( app, held );

                break;
            default:
                Near( app, BarrelTool, held );

                break;
        }
    }

    private const long BarrelTool = 42;
}
