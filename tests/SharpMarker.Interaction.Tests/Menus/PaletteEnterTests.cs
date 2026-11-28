using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Enter runs the focused row through the router: an All row opens its step, Backspace comes back, and a step's row applies.</summary>
public sealed class PaletteEnterTests
{
    private const int RowLimit = 40;

    [Fact]
    public void EnterOnAnAllRowOpensItsStepAndBackspaceReturnsToTheSearch( )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "line" );

        FocusAllRow( s );
        var all = Focused( s ).Label;
        s.Key( TestKeys.Enter );

        Assert.NotNull( Chip( s ) );
        Assert.Equal( "line", Query( s ).Label );
        Assert.True( Rows( s ).Count( row => row.Kind == WidgetKinds.Command ) > 5 );

        s
            .Key( TestKeys.CtrlU )
            .Key( TestKeys.Backspace );

        Assert.Null( Chip( s ) );
        Assert.Equal( "line", Query( s ).Label );
        Assert.Equal( all, Focused( s ).Label );

        s
            .Key( TestKeys.Enter )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( Tool.Line, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void EnterInTheFontStepSetsTheFont( )
    {
        var s = Step( PaletteCommandNames.Font )
            .Text( "Lecture Serif" )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( "Lecture Serif", s.Session.Tools.Text.Family );
    }

    [Fact]
    public void EnterInTheBoardStepSwitchesBoard( )
    {
        var s = Step( PaletteCommandNames.Board )
            .Text( "Sketches" )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( "Sketches", s.Session.Document.ActiveBoard.Name );
    }

    [Fact]
    public void EnterInTheColourStepUsesTheTypedColour( )
    {
        var s = Step( PaletteCommandNames.Colour )
            .Text( "#FF0001" )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( "#FF0001", s.Session.Tools.StyleFor( Tool.Pen ).Stroke.ToHex( ) );
    }

    private static Scenario Step( string command )
    {
        var s = Ready( );

        return s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( command ).Label )
            .Key( TestKeys.Enter );
    }

    private static Scenario Ready( )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { IdleFade = false } };
        var s = Scenario.Start( config, size: new( 1280, 800 ) );
        s.Command( CommandNames.NewBoard, BoardTemplates.Blackboard with { Name = "Sketches" } );
        s.Command( CommandNames.NewBoard, BoardTemplates.Whiteboard with { Name = "Lecture board" } );
        s.App.ConfigureFonts( new( [new( "Lecture Sans" ), new( "Lecture Serif" )] ) );
        s.Effects.Clear( );

        return s;
    }

    /// <summary>Moves down to the commands' All row, which a query with more than five commands shows after the fifth.</summary>
    private static void FocusAllRow( Scenario s )
    {
        for ( var step = 0; step < RowLimit && !IsAllCommandsRow( Focused( s ).Label ); step++ )
        {
            s.Key( TestKeys.Down );
        }

        Assert.True( IsAllCommandsRow( Focused( s ).Label ), Focused( s ).Label );
    }

    private static bool IsAllCommandsRow( string label ) =>
        label.StartsWith( "All ", StringComparison.Ordinal ) && label.EndsWith( " commands ›", StringComparison.Ordinal );

    private static WidgetVisual[] Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );

    private static WidgetVisual Focused( Scenario s ) => Rows( s ).Single( row => row.Focused || row.Hovered );

    private static WidgetVisual Query( Scenario s ) => ( WidgetVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == "palette:query" )
        .Payload;

    private static WidgetVisual? Chip( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "palette:chip" )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .SingleOrDefault( );
}
