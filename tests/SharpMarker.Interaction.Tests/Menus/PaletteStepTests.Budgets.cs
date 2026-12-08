using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests
{
    private const int WarmInputs = 100;

    private const int MeasuredInputs = 1000;

    // The display lists and the changed highlight nodes still allocate on a repaint.
    private const int MaximumRepaintBytesPerFrame = 4096;

    private const int PreviewCycleLimitMs = 50;

    private const int TypingBytesPerQuery = 256_000;

    private const int SearchFontCount = 1000;

    [Theory]
    [InlineData( PaletteCommandNames.Theme )]
    [InlineData( PaletteCommandNames.Colour )]
    [InlineData( PaletteCommandNames.Preset )]
    [InlineData( PaletteCommandNames.Font )]
    [InlineData( PaletteCommandNames.Board )]
    [InlineData( PaletteCommandNames.Page )]
    [InlineData( PaletteCommandNames.Template )]
    [InlineData( PaletteCommandNames.Session )]
    [InlineData( PaletteCommandNames.Profile )]
    [InlineData( PaletteCommandNames.Layout )]
    [InlineData( PaletteCommandNames.StatusPosition )]
    [InlineData( PaletteCommandNames.HudPosition )]
    [Trait( "Category", "Performance" )]
    public void WarmStepHoverAndRepaintStayWithinTheirAllocationBudgets( string command )
    {
        var s = Step( command );
        var text = UiText.English with { CommandPanel = new EnglishCommandPanelText( ) };
        s.App.ApplyConfiguration( s.App.State.Config, text );

        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );
        var rows = s.App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .ToArray( );

        var first = new PointerMoved( 0, rows[0].Bounds.Center, PointerButtons.None, Modifiers.None );
        var last = new PointerMoved( 0, rows[^1].Bounds.Center, PointerButtons.None, Modifiers.None );
        for ( var index = 0; index < WarmInputs; index++ )
        {
            HoverAndBuild( s, surface, first );
            HoverAndBuild( s, surface, last );
        }

        var inputBytes = 0L;
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < MeasuredInputs; index++ )
        {
            inputBytes += HoverAndBuild( s, surface, first );
            inputBytes += HoverAndBuild( s, surface, last );
        }

        var repaintBytes = GC.GetAllocatedBytesForCurrentThread( ) - before - inputBytes;
        var bytesPerFrame = ( double ) repaintBytes / (2 * MeasuredInputs);
        output.WriteLine( $"{command}: {inputBytes} bytes for {2 * MeasuredInputs} inputs, {bytesPerFrame:F1} bytes per repaint" );

        Assert.Equal( 0, inputBytes );
        Assert.InRange( bytesPerFrame, 0, MaximumRepaintBytesPerFrame );
        Assert.True( Focused( s ).Hovered );
    }

    private static long HoverAndBuild( Scenario s, ISurface surface, PointerMoved motion )
    {
        var before = GC.GetAllocatedBytesForCurrentThread( );
        surface.Handle( motion );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        s.App.Build( );

        return bytes;
    }

    [Fact]
    [Trait( "Category", "Performance" )]
    public void WarmTypingAcrossEntityGroupsHasBoundedAllocation( )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette );
        s.App.ConfigureFonts( new( Enumerable.Range( 0, SearchFontCount ).Select( index => new FontFamily( "Lecture Sans " + index ) ) ) );
        s.App.Build( );
        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );
        var query = new TextCommit( 0, "Lecture", 0, 0 );
        var clear = new KeyEvent( 0, KeyCode.U, "", true, false, Modifiers.Ctrl );
        for ( var index = 0; index < WarmInputs; index++ )
        {
            surface.Handle( clear );
            surface.Handle( query );
        }

        var watch = Stopwatch.StartNew( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < WarmInputs; index++ )
        {
            surface.Handle( clear );
            surface.Handle( query );
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        watch.Stop( );
        output.WriteLine( $"entity search: {bytes / WarmInputs} bytes per clear/query pair" );
        output.WriteLine( $"entity search with {SearchFontCount} fonts: {watch.Elapsed.TotalMilliseconds / WarmInputs:F3} ms per clear/query pair" );
        Assert.InRange( bytes / WarmInputs, 1, TypingBytesPerQuery );
        Assert.Contains( Rows( s ), row => row.Label == "Lecture board" );
    }

    [Theory]
    [InlineData( PaletteCommandNames.Font )]
    [InlineData( PaletteCommandNames.Profile )]
    [Trait( "Category", "Measurement" )]
    public void StepTypingAndHoverRemainResponsiveWithTheirRealPreviewDeadlines( string command )
    {
        var s = Step( command );
        var watch = Stopwatch.StartNew( );
        for ( var index = 0; index < WarmInputs; index++ )
        {
            s
                .Key( TestKeys.Home )
                .Key( TestKeys.End )
                .Advance( 80 );

            s.App.Build( );
        }

        watch.Stop( );
        output.WriteLine( $"{command}: {watch.Elapsed.TotalMilliseconds / WarmInputs:F3} ms per arrow/preview/frame cycle" );
        Assert.InRange( watch.Elapsed.TotalMilliseconds / WarmInputs, 0, PreviewCycleLimitMs );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }
}
