using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The side mouse buttons as shortcuts: a bound button and the modifiers held run its command as its key would, a release acts as a key's
/// release, the press and release never reach a surface as pointer input, and an unbound button does nothing.
/// </summary>
public sealed class MouseShortcutTests
{
    private const string Undo = "edit.undo";

    private const string Redo = "edit.redo";

    private const string PeekBoards = "scenes.peek-boards";

    private const int PeekShownMs = 1000;

    [Theory]
    [InlineData( MouseButton.Back, "MouseBack" )]
    [InlineData( MouseButton.Forward, "MouseForward" )]
    [InlineData( MouseButton.Extra1, "MouseExtra1" )]
    [InlineData( MouseButton.Extra2, "MouseExtra2" )]
    [InlineData( MouseButton.Extra3, "MouseExtra3" )]
    [InlineData( MouseButton.Extra4, "MouseExtra4" )]
    public void ABoundButtonRunsItsCommand( MouseButton button, string binding )
    {
        var s = Stroked( Bound( (Undo, binding) ) );

        Assert.Equal( 1, s.UndoCount );
        s.Press( 300, 300, button: button );

        Assert.Equal( 0, s.UndoCount );
        s.Release( button: button );
        Assert.Empty( s.Scene.Shapes );
    }

    /// <summary>The button runs the command with the modifiers held, and only with them.</summary>
    [Fact]
    public void AButtonWithModifiersRunsOnlyWithThoseModifiers( )
    {
        var s = Stroked( Bound( (Undo, "Ctrl+Shift+MouseForward") ) );

        s
            .Press( 300, 300, button: MouseButton.Forward )
            .Release( button: MouseButton.Forward )
            .Press( 300, 300, Modifiers.Ctrl, MouseButton.Forward )
            .Release( Modifiers.Ctrl, MouseButton.Forward );

        Assert.Equal( 1, s.UndoCount );
        s.Press( 300, 300, Modifiers.Ctrl | Modifiers.Shift, MouseButton.Forward );
        Assert.Equal( 0, s.UndoCount );
    }

    /// <summary>The names are case-insensitive when read, and a binding is read back in its canonical spelling.</summary>
    [Fact]
    public void ABindingInAnyCaseRunsTheCommand( )
    {
        var s = Stroked( Bound( (Undo, "ctrl+mouseback") ) );

        s.Press( 300, 300, Modifiers.Ctrl, MouseButton.Back );

        Assert.Equal( 0, s.UndoCount );
    }

    /// <summary>A press and a release are consumed, bound or not, and never show a surface a pointer button.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ThePressAndTheReleaseAreSwallowed( bool bound )
    {
        var s = bound ? Bound( (Undo, "MouseBack") ) : Scenario.Start( );
        var press = new PointerButton( 0, new( 300, 300 ), MouseButton.Back, true, Modifiers.None );
        var release = press with { Pressed = false };

        Assert.True( s.App.Handle( press ).Handled );
        Assert.False( s.App.Router.ButtonsHeld );
        Assert.True( s.App.Handle( release ).Handled );
        Assert.False( s.App.Router.ButtonsHeld );
    }

    [Fact]
    public void AnUnboundButtonDoesNothing( )
    {
        var s = Stroked( Scenario.Start( ) );
        var shapes = s.Scene.Shapes;

        s
            .Press( 300, 300, button: MouseButton.Extra2 )
            .Release( button: MouseButton.Extra2 );

        Assert.Equal( 1, s.UndoCount );
        Assert.Equal( shapes, s.Scene.Shapes );
        Assert.Null( s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    /// <summary>A side button over the canvas starts no stroke, bound or not.</summary>
    [Fact]
    public void AButtonNeverDraws( )
    {
        var s = Bound( (Redo, "MouseBack") )
            .Press( 200, 200, button: MouseButton.Back )
            .Move( 260, 240 )
            .Move( 320, 260 )
            .Release( button: MouseButton.Back );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    /// <summary>On a palette row a side button is no click: the palette stays and the row's command does not run.</summary>
    [Fact]
    public void AButtonOnAPanelClicksNothing( )
    {
        var s = Stroked( Scenario.Start( size: new( 1280, 800 ) ) )
            .Key( TestKeys.CtrlK )
            .Text( "undo" );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow ).Bounds.Center;

        s
            .Press( row.X, row.Y, button: MouseButton.Back )
            .Release( button: MouseButton.Back );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( 1, s.UndoCount );
    }

    /// <summary>A button does what its key does when a modal panel owns the keyboard: nothing here, as for Ctrl+Z over the palette.</summary>
    [Fact]
    public void AModalPanelDecidesForTheButtonAsForTheKey( )
    {
        var keyed = Stroked( Scenario.Start( size: new( 1280, 800 ) ) )
            .Key( TestKeys.CtrlK )
            .Key( TestKeys.CtrlZ );

        var buttoned = Stroked( BoundIn( new( 1280, 800 ), (Undo, "MouseBack") ) )
            .Key( TestKeys.CtrlK )
            .Press( 300, 300, button: MouseButton.Back );

        Assert.Contains( TestSurfaceNames.Palette, keyed.Surfaces );
        Assert.Contains( TestSurfaceNames.Palette, buttoned.Surfaces );
        Assert.Equal( keyed.UndoCount, buttoned.UndoCount );
        Assert.Equal( 1, buttoned.UndoCount );
    }

    /// <summary>Recording a shortcut takes the button, with the modifiers held, as the chord.</summary>
    [Fact]
    public void RecordingTakesTheButton( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Key( TestKeys.CtrlK )
            .Text( "undo" )
            .Key( TestKeys.CtrlE )
            .Press( 300, 300, Modifiers.Ctrl, MouseButton.Back );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;

        Assert.Equal( ["Ctrl+MouseBack"], saved.Keybindings[new( Undo )] );
        Assert.Equal( "Undo now runs on Ctrl+Mouse Back (was Ctrl+Z)", s.App.State.Notices.Text );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
        s.Release( Modifiers.Ctrl, MouseButton.Back );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    /// <summary>A button another command has is refused by name, as a key is, and the panel stays for another try.</summary>
    [Fact]
    public void RecordingRefusesAButtonAnotherCommandHas( )
    {
        var s = BoundIn( new( 1280, 800 ), (Redo, "MouseExtra1") )
            .Key( TestKeys.CtrlK )
            .Text( "undo" )
            .Key( TestKeys.CtrlE )
            .Press( 300, 300, button: MouseButton.Extra1 );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Contains( "shortcut-capture", s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "shortcut-capture:refusal" );
    }

    /// <summary>A command that acts when its key is released acts when the button is: a tap opens the boards panel, as F3's tap does.</summary>
    [Fact]
    public void AReleaseActsAsTheKeysRelease( )
    {
        var s = Bound( (PeekBoards, "MouseExtra1") )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Press( 300, 300, button: MouseButton.Extra1 );

        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        s
            .Advance( 100 )
            .Release( button: MouseButton.Extra1 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>
    /// A release the pointer took elsewhere never comes: the pointer leaving ends the held command as a lost keyboard focus would, with
    /// neither the tap's boards panel nor a choice.
    /// </summary>
    [Fact]
    public void ThePointerLeavingEndsAHeldButtonsCommand( )
    {
        var s = Bound( (PeekBoards, "MouseExtra1") )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Press( 300, 300, button: MouseButton.Extra1 )
            .Advance( PeekShownMs );

        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        s
            .Send( new PointerLeft( s.App.State.Clock.Timestamp ) )
            .Advance( 100 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>
    /// The mouse lost while its button holds the peek, as when the pointer leaves for another output with a pen still near, ends it the same
    /// way: no boards panel within the tap's time, and no switch to a card chosen meanwhile.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LosingTheMouseEndsAHeldButtonsCommandWithoutATapOrAChoice( bool chooseAnother )
    {
        var s = Bound( (PeekBoards, "MouseExtra1") )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Press( 300, 300, button: MouseButton.Extra1 );
        var scene = s.App.State.Scene.Id;
        if ( chooseAnother )
        {
            s
                .Advance( PeekShownMs )
                .Send( new KeyEvent( s.App.State.Clock.Timestamp, KeyCode.ArrowRight, "", true, false, Modifiers.None ) );
        }
        else
        {
            s.Advance( 100 );
        }

        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        s.Send( new MouseShortcutsLost( s.App.State.Clock.Timestamp ) );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( scene, s.App.State.Scene.Id );
    }

    /// <summary>The palette finds a mouse shortcut by its label and by the spelling the file keeps; the label is what is shown.</summary>
    [Theory]
    [InlineData( "Ctrl+MouseBack" )]
    [InlineData( "ctrl+mouse back" )]
    [InlineData( "Ctrl+Mouse Back" )]
    public void ThePaletteFindsAShortcutByEitherSpelling( string query )
    {
        var config = new AppConfig { Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( Undo ), ["Ctrl+MouseBack"] ) };
        var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );

        Assert.Contains( catalog.Search( query ), command => command.Id == new CommandId( Undo ) );
        Assert.Equal( "Ctrl+Mouse Back", Assert.Single( catalog.Bindings( new( Undo ) ) ).Display );
    }

    /// <summary>In passthrough the desktop has the clicks, so a side button runs nothing.</summary>
    [Fact]
    public void PassthroughLeavesTheButtonsToTheDesktop( )
    {
        var s = Stroked( Bound( (Undo, "MouseBack") ) );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        s
            .Press( 300, 300, button: MouseButton.Back )
            .Release( button: MouseButton.Back );

        Assert.Equal( 1, s.UndoCount );
    }

    private static Scenario Stroked( Scenario s ) => s
        .Press( 200, 200 )
        .Move( 260, 240 )
        .Release( );

    private static Scenario Bound( params (string Id, string Key)[] bindings ) => BoundIn( new( 800, 600 ), bindings );

    private static Scenario BoundIn( Size2 size, params (string Id, string Key)[] bindings )
    {
        var config = new AppConfig( );
        foreach ( var (id, key) in bindings )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( id ), [key] ), KeybindingOrder = [.. config.KeybindingOrder, new( id )] };
        }

        return Scenario.Start( config, size: size );
    }
}
