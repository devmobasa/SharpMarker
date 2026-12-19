using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// When the palette finds nothing for what was typed, it shows the commands the query nearly names as ordinary command rows under
/// Close matches: Enter runs one or opens its step, Ctrl+E changes its shortcut, and an unavailable one says why.
/// </summary>
public sealed partial class PaletteCloseMatchTests
{
    private const string Heading = "Close matches";

    [Fact]
    public void ATypoShowsCloseMatchesAndEnterRunsTheFirst( )
    {
        var s = Palette( "rectangel" );

        Assert.Equal( Heading, Rows( s )[0].Label );
        Assert.Equal( "Rectangle tool", Focused( s ).Label );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ACloseMatchThatOpensAStepOpensIt( )
    {
        var s = Palette( "intrface theme" );

        Assert.Equal( Heading, Rows( s )[0].Label );
        Assert.Equal( "Interface theme…", Focused( s ).Label );

        s.Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Contains( Rows( s ), row => row.Kind == WidgetKinds.SectionHeader && row.Label == "Interface theme" );
    }

    [Fact]
    public void CtrlEOnACloseMatchChangesItsShortcut( )
    {
        var s = Palette( "rectangel" )
            .Key( TestKeys.CtrlE )
            .Key( "Ctrl+Alt+Shift+F10" );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( ["Ctrl+Shift+Alt+F10"], saved.Keybindings[new( CommandIds.ToolRectangle )] );
    }

    [Fact]
    public void EnterOnAnUnavailableCloseMatchSaysWhyAndRunsNothing( )
    {
        var s = Palette( "dupliacte selected" );
        var shapes = s.Scene.Shapes;

        Assert.Equal( "Duplicate selected objects", Focused( s ).Label );
        Assert.False( Focused( s ).Enabled );

        s.Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( shapes, s.Scene.Shapes );
        Assert.Empty( s.Effects );
        Assert.Equal( "Select an object first · Rebind Ctrl+Enter", Hint( s ) );
    }

    [Fact]
    public void HelpThatFindsNothingHandsTheQueryToThePaletteAndItsCloseMatches( )
    {
        var s = Ready( )
            .Command( CommandNames.ToggleHelp )
            .Key( TestKeys.Enter )
            .Text( "rectangel" );

        s.Key( TestKeys.Enter, repeat: true );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );

        s
            .Key( TestKeys.Enter, pressed: false )
            .Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( Heading, Rows( s )[0].Label );
        Assert.Equal( "Rectangle tool", Focused( s ).Label );
    }

    [Theory]
    [InlineData( "ctrl rectangel" )]
    [InlineData( "..." )]
    [InlineData( "#FF0001" )]
    [InlineData( "zzzzzznotacommand" )]
    public void SomeQueriesShowNoCloseMatches( string query )
    {
        var s = Palette( query );

        Assert.DoesNotContain( Rows( s ), row => row.Label == Heading );
    }

    [Fact]
    public void AStepShowsNoCloseMatches( )
    {
        var s = Ready( );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( PaletteCommandNames.Colour ).Label )
            .Key( TestKeys.Enter )
            .Text( "rectangel" );

        Assert.DoesNotContain( Rows( s ), row => row.Label == Heading );
    }

    private static Scenario Palette( string query ) => Ready( )
        .Command( CommandNames.OpenCommandPalette )
        .Text( query );

    private static Scenario Ready( )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { IdleFade = false } };
        var s = Scenario.Start( config, size: new( 1280, 800 ) );
        s.Effects.Clear( );

        return s;
    }

    private static WidgetVisual[] Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );

    private static WidgetVisual Focused( Scenario s ) => Rows( s ).Single( row => row.Focused || row.Hovered );

    private static string Hint( Scenario s ) => (( WidgetVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == "palette:hint" )
        .Payload).Label;
}
