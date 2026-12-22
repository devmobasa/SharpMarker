using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class KeybindingResolutionTests
{

    [Fact]
    public void UsControlShiftSixRemainsReachableWhenShiftIsConsumed( )
    {
        var chord = KeyChord.ResolveKeysym( '^', Modifiers.Ctrl | Modifiers.Shift, shiftConsumed: true, unmodifiedKeysym: '6' );
        var s = Scenario.Start( );
        var press = new KeyEvent( 0, chord.Key, "", true, false, chord.Modifiers );

        // Ctrl+Shift+6 goes to board 6, as in Wayscriber.
        Assert.Equal( [CommandNames.SwitchBoard6], s.App.Commands.Matches( press )
            .Select( command => command.Name ) );
    }

    [Theory]
    [InlineData( '"', '\'', ( KeyCode ) '"' )]
    [InlineData( '*', '+', ( KeyCode ) '*' )]
    public void ShiftedNonDigitKeysDoNotBecomeDigits( char shifted, char plain, KeyCode expected )
    {
        var resolved = KeyChord.ResolveKeysym( shifted, Modifiers.Shift, true, plain );
        Assert.Equal( expected, resolved.Key );
    }

    [Theory]
    [InlineData( '+', '=', KeyCode.Equal, Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( '_', '-', KeyCode.Minus, Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( '?', '/', ( KeyCode ) '?', Modifiers.Ctrl )]
    [InlineData( '"', '\'', ( KeyCode ) '"', Modifiers.Ctrl )]
    [InlineData( '*', '+', KeyCode.Equal, Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( '1', '&', KeyCode.Digit1, Modifiers.Ctrl | Modifiers.Shift )]
    public void ConsumedShiftPreservesProducedSymbolsAcrossLayouts( char produced, char plain, KeyCode key, Modifiers expected )
    {
        Assert.Equal( new KeyChord( key, expected ), KeyChord.ResolveKeysym( produced, Modifiers.Ctrl | Modifiers.Shift, true, plain ) );
    }

    /// <summary>The name of a key's keysym parses to the key itself, for every key that a binding can name.</summary>
    [Fact]
    public void EveryBindableKeyKeepsItsKeysymsName( )
    {
        foreach ( var key in Enum.GetValues<KeyCode>( ) )
        {
            if ( key == KeyCode.None || ReservedKeyCodes.IsReserved( ( uint ) key ) )
            {
                continue;
            }

            var name = ShortcutChordRule.NameOf( ( uint ) key );
            Assert.True( KeyChordParser.TryParse( name!, out var parsed, out _ ), $"{key} is named {name}" );
            Assert.Equal( new( key, Modifiers.None ), parsed.Chord );
        }
    }

    [Fact]
    public void ShiftedUserDigitBindingsFireThroughKeysymNormalization( )
    {
        foreach ( var mods in new[] { Modifiers.Shift, Modifiers.Alt | Modifiers.Shift } )
        {
            var config = new AppConfig
            {
                Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( Scenario
                    .Start( )
                    .App.Commands.Get( CommandNames.EnterRectangleMode )
                    .Id, [mods.HasFlag( Modifiers.Alt ) ? "Alt+Shift+1" : "Shift+1"] )
            };

            var s = Scenario.Start( config );
            var chord = KeyChord.ResolveKeysym( '!', mods, true, '1' );
            s.Send( new KeyEvent( 0, chord.Key, "!", true, false, chord.Modifiers ) );
            Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        }
    }

    [Fact]
    public void ConfiguredBindingsKeepOwnerPriorityWarnNonBindableAndTrimEmptyUnbinds( )
    {
        var config = new AppConfig
        {
            KeybindingOrder = [new( "edit.redo" ), new( "edit.undo" )],
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>
                .Empty.Add( new( "edit.redo" ), ["F2"] )
                .Add( new( "edit.undo" ), ["F2"] )
                .Add( new( "input.set-drawing-color" ), ["F4"] )
                .Add( new( CommandIds.ToolPen ), ["", "  "] )
        };

        var commands = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );
        Assert.Equal( "redo", Assert.Single( commands.Matches( new( 0, KeyCode.F2, "", true, false, Modifiers.None ) ) )
            .Name );

        Assert.Contains( commands.BindingIssues, issue => issue.Contains( "cannot be bound", StringComparison.Ordinal ) );
        Assert.Empty( commands.Bindings( new( CommandIds.ToolPen ) ) );
        Assert.All( commands.BindingIssues,
            issue => Assert.True( issue.Contains( "conflicts", StringComparison.Ordinal ) || issue.Contains( "cannot be bound", StringComparison.Ordinal ),
                issue ) );
    }

    [Fact]
    public void MixedChordGroupCannotFallBackToACommandBlockedByTyping( )
    {
        var session = Session.Create( );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Text ),
            Text = "keep",
            TextStyle = session.Tools.Text
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }] } };
        var app = new InteractionController( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session,
            [new( "Ctrl+G", [new( "edit.delete-selected" ), new( "zoom.zoom-out" )] )] );

        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.EditSelectionText );
        app.Handle( new KeyEvent( 0, KeyCode.G, "", true, false, Modifiers.Ctrl ) );
        Assert.Same( shape, Assert.Single( app.State.Scene.Shapes ) );
        Assert.Contains( app.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.Text );
    }
}
