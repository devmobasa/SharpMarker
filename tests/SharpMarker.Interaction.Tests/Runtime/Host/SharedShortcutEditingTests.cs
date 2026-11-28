using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Editing a shared default must not take another command's effective key away.</summary>
public sealed class SharedShortcutEditingTests
{
    [Theory]
    [InlineData( "replace" )]
    [InlineData( "remove" )]
    [InlineData( "add" )]
    public void AnOverrideThatWouldBreakUnchangedSharingIsRefused( string edit )
    {
        var s = Open( new( ), "copy shapes" )
            .Key( TestKeys.CtrlE );

        var before = OtherKeys( s, "edit.copy" );
        EditUnsharedKey( s, edit );

        Assert.Equal( before, OtherKeys( s, "edit.copy" ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( "Not changed: Ctrl+C would be removed from Screenshot: full screen to clipboard", s.App.State.Notices.Text );
        Assert.Contains( "shortcut-capture", s.Surfaces );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "shortcut-capture:refusal" &&
            (( WidgetVisual ) node.Payload).Label == s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "replace" )]
    [InlineData( "remove" )]
    public void ChangingOneKeyCannotHandItToAShadowedCommand( string edit )
    {
        var config = new AppConfig( );
        config = config with
        {
            Keybindings = config.Keybindings
                .SetItem( new( "edit.redo" ), ["F8", "Ctrl+Y"] )
                .SetItem( new( "edit.undo" ), ["F8"] ),
            KeybindingOrder = [new( "edit.redo" ), new( "edit.undo" )]
        };

        var s = Open( config, "redo" )
            .Key( TestKeys.CtrlE );

        var before = OtherKeys( s, "edit.redo" );
        if ( edit == "remove" )
        {
            s.Key( TestKeys.Delete );
        }
        else
        {
            s.Key( TestKeys.Enter )
                .Key( TestKeys.F7 );
        }

        Assert.Equal( before, OtherKeys( s, "edit.redo" ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( "Not changed: F8 would be added to Undo", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "replace" )]
    [InlineData( "remove" )]
    [InlineData( "clear" )]
    public void GivingUpASharedKeyKeepsEveryOtherCommandsKeys( string edit )
    {
        var s = Open( new( ), "copy shapes" );
        var before = OtherKeys( s, "edit.copy" );
        if ( edit == "clear" )
        {
            s.Key( TestKeys.CtrlDelete );
        }
        else
        {
            s.Key( TestKeys.CtrlE );
            if ( edit == "remove" )
            {
                s.Key( TestKeys.Delete );
            }
            else
            {
                s.Key( TestKeys.Enter )
                    .Key( TestKeys.F7 );
            }
        }

        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( before, OtherKeys( s, "edit.copy" ) );
        var saved = s
            .Effects.OfType<SaveConfiguration>( )
            .Single( ).Config;
        s.App.ApplyConfiguration( saved );

        Assert.Equal( before, OtherKeys( s, "edit.copy" ) );
    }

    [Theory]
    [InlineData( "set" )]
    [InlineData( "clear" )]
    [InlineData( "reset" )]
    public void EditingTheSingleKeySharedCommandKeepsCopyShapesKeys( string edit )
    {
        var config = new AppConfig( );
        if ( edit == "reset" )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( "share.capture-clipboard-full" ), ["F7"] ) };
        }

        var s = Open( config, "screenshot full screen clipboard" );
        var before = OtherKeys( s, "share.capture-clipboard-full" );
        switch ( edit )
        {
            case "set":
                s.Key( TestKeys.CtrlE )
                    .Key( TestKeys.F7 );

                break;
            case "clear":
                s.Key( TestKeys.CtrlDelete );

                break;
            case "reset":
                s.Key( TestKeys.CtrlR );

                break;
        }

        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( before, OtherKeys( s, "share.capture-clipboard-full" ) );
    }

    [Theory]
    [InlineData( "copy canvas png", "share.copy-canvas-png", "Ctrl+Alt+Shift+E", "Copy canvas PNG is back to Ctrl+Shift+Alt+E" )]
    [InlineData( "redo", "edit.redo", "Ctrl+Y;Ctrl+Shift+Z", "Redo is back to Ctrl+Shift+Z / Ctrl+Y" )]
    public void ResetComparesChordSetsInsteadOfTheirSpellingOrOrder( string query, string id, string keys, string notice )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( id ), [.. keys.Split( ';' )] ) };
        var s = Open( config, query )
            .Key( TestKeys.CtrlR );

        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    private static void EditUnsharedKey( Scenario s, string edit )
    {
        s.Key( edit == "add" ? TestKeys.End : TestKeys.ArrowRight );
        if ( edit == "remove" )
        {
            s.Key( TestKeys.Delete );
        }
        else
        {
            s.Key( TestKeys.Enter )
                .Key( TestKeys.F7 );
        }
    }

    private static Scenario Open( AppConfig config, string query ) => Scenario.Start( config, size: new( 1280, 800 ) )
        .Key( TestKeys.CtrlK )
        .Text( query );

    private static string[] OtherKeys( Scenario s, string edited ) =>
    [
        .. s
            .App.Commands.All
            .Where( command => command.Id.Value != edited )
            .SelectMany( command => s.App.Commands
                .Bindings( command.Id )
                .Select( chord => command.Id.Value + ":" + chord.Chord ) )
    ];
}
