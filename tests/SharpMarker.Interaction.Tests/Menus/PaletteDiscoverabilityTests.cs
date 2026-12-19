using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteDiscoverabilityTests
{
    [Fact]
    public void LogFolderIsOfferedWhenTheHostSuppliesItsPath( )
    {
        const string label = "Open log folder";
        var s = Scenario.Start( );
        s.Command( CommandNames.OpenCommandPalette ).Text( label );
        Assert.DoesNotContain( Rows( s ), row => row.Label == label );

        var folder = Path.Combine( "profile", "logs" );
        s = Scenario.Start( );
        s.App.ConfigureLogFolder( folder );
        s.Command( CommandNames.OpenCommandPalette ).Text( label );
        Assert.Contains( Rows( s ), row => row.Label == label && row.Focused );
        s.Key( TestKeys.Enter );

        var link = Assert.Single( s.Effects.OfType<LaunchTrayLink>( ) );
        Assert.Equal( CommandNames.OpenLogFolder, link.Link );
        Assert.Equal( folder, link.Target );
    }

    [Fact]
    public void EmptyQueryGroupsSuggestionsBeforeTheCatalogueAndHeadingsNeverTakeFocus( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette );
        var rows = Rows( s );
        Assert.Equal( WidgetKinds.SectionHeader, rows[0].Kind );
        Assert.Equal( "Suggested", rows[0].Label );
        Assert.Contains( rows, row => row.Kind == WidgetKinds.SectionHeader && row.Label == "All commands" );
        Assert.Equal( rows.Where( row => row.Kind == WidgetKinds.Command ).Select( row => row.Label ).Distinct( ),
            rows.Where( row => row.Kind == WidgetKinds.Command ).Select( row => row.Label ) );
        Assert.DoesNotContain( rows, row => row.Kind == WidgetKinds.SectionHeader && row.Focused );
        s.Key( TestKeys.Down );
        Assert.DoesNotContain( Rows( s ), row => row.Kind == WidgetKinds.SectionHeader && row.Focused );
    }

    [Fact]
    public void SuggestionsLeadSomewhereAndNeverThrowWorkAway( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette );

        var suggested = Rows( s )
            .SkipWhile( row => row.Label != "Suggested" )
            .Skip( 1 )
            .TakeWhile( row => row.Kind == WidgetKinds.Command )
            .ToArray( );

        Assert.Equal( ["Capture region with review", "Copy text from screen", "Go to whiteboard", "Enter presenter mode", "Go to page…", "Manage sessions…"],
            suggested.Select( row => row.Label ) );
        Assert.DoesNotContain( suggested, row => row.Destructive );
    }

    [Fact]
    public void RowsUnderTheEmptyPalettesHeadingsLeaveTheGroupToTheHeading( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( "Rectangle tool" ).Key( TestKeys.Enter );

        s.Command( CommandNames.OpenCommandPalette );

        var rows = Rows( s );
        Assert.Equal( ["Recent", "Rectangle tool"], rows.Take( 2 ).Select( row => row.Label ) );
        Assert.Null( rows[1].Detail );
        Assert.Contains( rows, row => row is { Label: "Capture region with review", Detail: null } );
    }

    [Fact]
    public void FooterFollowsTheHighlightedRowAndKeepsItsRefusalReason( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( "Pen tool" );
        Assert.Equal( "Run Enter · Rebind Ctrl+Enter", Hint( s ) );

        s.Key( "Ctrl+U" ).Text( "Back to last page" );

        Assert.Equal( "No page to go back to · Rebind Ctrl+Enter", Hint( s ) );
    }

    [Fact]
    public void FooterNamesEachActionBesideItsKeyAndLeadsWithTheRefusalReason( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( "Pen tool" );
        var runnable = Keys( s );

        s.Key( "Ctrl+U" ).Text( "Back to last page" );
        var refused = Keys( s );

        Assert.Null( runnable.Lead );
        Assert.Equal( [new KeyHint( "Run", "Enter" ), new KeyHint( "Rebind", "Ctrl+Enter" )], runnable.Hints );
        Assert.Equal( "No page to go back to", refused.Lead );
        Assert.Equal( [new KeyHint( "Rebind", "Ctrl+Enter" )], refused.Hints );
    }

    [Theory]
    [InlineData( "Colour", "Colour…" )]
    [InlineData( "Color", "Colour…" )]
    [InlineData( "font", "Font…" )]
    [InlineData( "Go to page", "Go to page…" )]
    public void ACommandNamedExactlyByTheQueryComesFirst( string query, string label )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( query );

        var first = Rows( s )[1];

        Assert.Equal( label, first.Label );
        Assert.True( first.Focused );
    }

    [Theory]
    [InlineData( "color", "Colour: Red", "Colour" )]
    [InlineData( "colour", "Colour: Red", "Colour" )]
    [InlineData( "center", "Align centre", "centre" )]
    public void EitherSpellingMarksTheWordTheLabelSpells( string query, string label, string marked )
    {
        var runs = Commands.CommandCatalog.Emphasis( label, query );

        Assert.Equal( [marked], runs.Where( run => run.Emphasised ).Select( run => run.Text ) );
    }

    [Fact]
    public void TheSearchFieldShowsATextCursorAndItsClearButtonAPointingHand( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Advance( 1100 );
        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );
        var field = s.App.Build( ).Single( node => node.Key.Owner == "palette:field" ).Bounds;
        var clear = new Point2( field.Right - 4, field.Center.Y );

        var empty = surface.Cursor( clear );
        s.Text( "pen" );
        var typed = surface.Cursor( clear );
        var text = surface.Cursor( field.Center );
        var below = surface.Cursor( new( field.Center.X, field.Bottom + 40 ) );

        Assert.Equal( "text", empty );
        Assert.Equal( "pointer", typed );
        Assert.Equal( "text", text );
        Assert.Equal( "default", below );
    }

    private static string Hint( Scenario s ) =>
        (( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload).Label;

    private static KeyHints Keys( Scenario s ) =>
        ( KeyHints ) (( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload).Decoration!;

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );
}
