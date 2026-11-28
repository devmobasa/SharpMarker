using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Palette rows read like menu rows, and a list shows one current row whether the pointer or the keyboard moved it.</summary>
public sealed class PaletteLookTests
{
    [Fact]
    public void PaletteRowsCarryAnIconTheirCategoryAndRecentUseFirst( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Rectangle tool" )
            .Key( TestKeys.Enter );

        s.Command( CommandNames.OpenCommandPalette );

        var commands = Rows( s ).Where( row => row.Kind == WidgetKinds.Command ).ToArray( );
        var first = commands[0];
        Assert.Equal( "Rectangle tool", first.Label );
        Assert.Equal( "Recent", first.Detail );
        Assert.Equal( "tool.rectangle", first.IconKey );
        Assert.All( commands
            .Skip( 1 ), row => Assert.False( string.IsNullOrEmpty( row.Detail ) || row.Detail == "Recent" ) );
    }

    [Fact]
    public void ThePointerAndTheKeyboardMoveTheSameSingleHighlight( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.OpenCommandPalette );

        var third = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .ElementAt( 2 ).Bounds.Center;

        s.Move( third.X, third.Y );

        var rows = Rows( s );
        Assert.Equal( 1, rows.Count( row => row is { Hovered: true } or { Focused: true } ) );
        Assert.True( rows[2].Hovered );
        Assert.DoesNotContain( rows, row => row.Focused );

        s.Key( TestKeys.ArrowDown );

        rows = Rows( s );
        Assert.Equal( 1, rows.Count( row => row is { Hovered: true } or { Focused: true } ) );
        Assert.True( rows[3].Focused );
    }

    [Fact]
    public void TheToolbarsColourChipOpensThePickerJustBelowItWithLabelledActions( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        var picker = s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker" ).Bounds;

        Assert.Equal( chip.Left, picker.Left, 1f );
        Assert.InRange( picker.Top, chip.Bottom, chip.Bottom + 16 );
        Assert.Equal( ["Copy", "Paste", "Pick"], new[] { "copy", "paste", "sample" }.Select( name => Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "picker:" + name )
                .Payload )
            .Label ) );
    }

    [Fact]
    public void TextBeingEditedHasADashedFrameUpToItsWrapHandle( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "framed" );

        var frame = Assert.Single( s
            .App.Build( )
            .Where( node => node.Payload is TextFrameVisual ) );

        var wrap = s
            .App.Build( )
            .Single( node => node.Key.Owner == "text-wrap" ).Bounds;

        Assert.True( frame.Bounds is { Left: < 200, Top: < 200 } );
        Assert.InRange( wrap.Left - frame.Bounds.Right, -12, 16 );

        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is TextFrameVisual );
    }

    private static WidgetVisual[] Rows( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Select( node => Assert.IsType<WidgetVisual>( node.Payload ) )
    ];
}
