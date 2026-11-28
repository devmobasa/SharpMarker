using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PickerPlacementTests
{
    [Theory]
    [InlineData( 20, 20, 1 )]
    [InlineData( 1100, 20, 1 )]
    [InlineData( 20, 820, 1 )]
    [InlineData( 1100, 820, 1 )]
    [InlineData( 600, 430, 1 )]
    [InlineData( 20, 20, 2 )]
    [InlineData( 1100, 820, 2 )]
    public void PlacementFlipsAndFitsWithoutCoveringItsAnchor( float x, float y, float scale )
    {
        var free = new Rect2( 0, 0, 1280 * scale, 900 * scale );
        var anchor = new Rect2( x * scale, y * scale, (x + 40) * scale, (y + 24) * scale );
        var placed = PickerPlacement.Place( free, new( 300 * scale, 500 * scale ), anchor );
        Assert.InRange( placed.Bounds.Left, free.Left, free.Right );
        Assert.InRange( placed.Bounds.Top, free.Top, free.Bottom );
        Assert.InRange( placed.Bounds.Right, free.Left, free.Right );
        Assert.InRange( placed.Bounds.Bottom, free.Top, free.Bottom );
        Assert.Null( placed.Bounds.Intersect( anchor ) );
    }

    [Fact]
    public void ASidePickerOnAShortOutputPutsItsLeadingControlsNearestTheAnchor( )
    {
        var anchor = new Rect2( 600, 450, 620, 475 );
        var placed = PickerPlacement.Place( new( 0, 0, 1280, 600 ), new( 300, 500 ), anchor );
        Assert.Null( placed.Bounds.Intersect( anchor ) );
        Assert.True( placed.Upward );
        Assert.Equal( 600, placed.Bounds.Bottom );
    }

    [Fact]
    public void PlacementAvoidsTheInputMethodsReportedCandidateWindow( )
    {
        var caret = new Rect2( 400, 200, 404, 230 );
        var candidates = new Rect2( 350, 235, 800, 500 );
        var placed = PickerPlacement.Place( new( 0, 0, 1280, 900 ), new( 300, 500 ), caret, candidates );
        Assert.Null( placed.Bounds.Intersect( caret ) );
        Assert.Null( placed.Bounds.Intersect( candidates ) );
    }

    [Theory]
    [InlineData( false, 20, 100 )]
    [InlineData( false, 1050, 100 )]
    [InlineData( false, 20, 820 )]
    [InlineData( false, 1050, 820 )]
    [InlineData( true, 20, 100 )]
    [InlineData( true, 1050, 100 )]
    [InlineData( true, 20, 820 )]
    [InlineData( true, 1050, 820 )]
    public void BothPickersAvoidTheEditedLineAndReportedImeWindowAtEveryCorner( bool fonts, float x, float y )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) ).Command( CommandNames.EnterTextMode )
            .Press( x, y ).Release( ).Text( "Text near an edge" );
        var caret = Assert.IsType<TextInputSnapshot>( s.App.Router.TextInput ).CursorRect;
        var ime = new Rect2( MathF.Max( 0, caret.Left - 80 ), caret.Bottom + 4, MathF.Min( 1280, caret.Left + 160 ),
            MathF.Min( 900, caret.Bottom + 90 ) );
        s.Send( new TextPreedit( 0, "字", 0, 1 ) { CandidateRect = ime } );
        if ( fonts )
        {
            s.App.ConfigureFonts( new( [new( "Sans" ), new( "Serif" )] ) );
            s.Command( CommandNames.OpenFontPicker );
        }
        else
        {
            s.App.OpenColorPicker( );
        }

        var owner = fonts ? "fonts:panel" : "picker";
        var bounds = s.App.Build( ).Single( node => node.Key.Owner == owner ).Bounds;
        Assert.Null( bounds.Intersect( caret ) );
        Assert.Null( bounds.Intersect( ime ) );
        Assert.InRange( bounds.Left, 0, 1280 );
        Assert.InRange( bounds.Right, 0, 1280 );
        Assert.InRange( bounds.Top, 0, 900 );
        Assert.InRange( bounds.Bottom, 0, 900 );
    }

    [Fact]
    public void AFlippedFontListMovesFocusInTheArrowKeysVisualDirection( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) ).Command( CommandNames.EnterTextMode )
            .Press( 500, 750 ).Release( ).Text( "Bottom line" );
        s.App.ConfigureFonts( new( [new( "Sans" ), new( "Serif" ), new( "Monospace" )] ) );
        s.Command( CommandNames.OpenFontPicker );
        var rows = s.App.Build( ).Where( node => node.Key.Owner == "fonts:row" ).ToArray( );
        Assert.True( rows[1].Bounds.Top < rows[0].Bounds.Top );
        s.Key( TestKeys.ArrowUp );
        var focused = Assert.Single( s.App.Build( ), node => node.Key.Owner == "fonts:row" && node.Payload is WidgetVisual { Focused: true } );
        Assert.Equal( rows[1].Key, focused.Key );
        s.Key( TestKeys.ArrowDown );
        Assert.Contains( s.App.Build( ), node => node.Key == rows[0].Key && node.Payload is WidgetVisual { Focused: true } );
    }

    [Fact]
    public void SelectionPrecedesTheOpenerAndCaptionsNameTheEditAndQuickColourKey( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) ).Command( CommandNames.EnterRectangleMode )
            .Press( 400, 650 ).Move( 600, 750 ).Release( )
            .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        s.App.Widgets.OpenPropertyColor( "fill", new( 1200, 40, 1250, 70 ) );
        var picker = s.App.Build( ).Single( node => node.Key.Owner == "picker" );
        Assert.Equal( "Fill · 1 shape", Assert.IsType<ColorPickerVisual>( picker.Payload ).Labels.Title );
        Assert.Null( picker.Bounds.Intersect( new( 398, 648, 602, 752 ) ) );
        s.Key( TestKeys.Escape );
        s.Key( TestKeys.Escape );
        s.App.Widgets.RecolorSwatch( 1, new( 20, 20, 50, 40 ) );
        var quick = s.App.Build( ).Single( node => node.Key.Owner == "picker" );
        Assert.Equal( "Quick colour 2 · G", Assert.IsType<ColorPickerVisual>( quick.Payload ).Labels.Title );
    }

    [Fact]
    public void TheColourPickerUsesTheCaretBeforeTheOpenerAndRevertTracksChanges( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 700 )
            .Release( )
            .Text( "editing here" );

        var caret = Assert.IsType<TextInputSnapshot>( s.App.Router.TextInput ).CursorRect;
        s.App.OpenColorPicker( );
        var nodes = s.App.Build( );
        var picker = nodes.Single( node => node.Key.Owner == "picker" );
        Assert.Null( picker.Bounds.Intersect( caret ) );
        Assert.Equal( "Text colour", Assert.IsType<ColorPickerVisual>( picker.Payload ).Labels.Title );
        Assert.False( Revert( s ).Enabled );
        Assert.False( Revert( s ).Destructive );
        s.Text( "#123456" );
        Assert.True( Revert( s ).Enabled );
        Assert.True( Revert( s ).Destructive );
    }

    private static WidgetVisual Revert( Scenario s ) => Assert.IsType<WidgetVisual>( s.App.Build( )
        .Single( node => node.Key.Owner == "picker:revert" ).Payload );
}
