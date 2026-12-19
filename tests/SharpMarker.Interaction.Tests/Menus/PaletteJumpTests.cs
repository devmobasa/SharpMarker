using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Getting around by name and back again: an exact name wins Enter, and the page just left is one command away.</summary>
public sealed class PaletteJumpTests
{
    [Fact]
    public void AnExactPageNameGoesAboveCommandsSoEnterGoesThere( )
    {
        var s = Pages( "Print notes" );
        var page = s.Scene.Id;
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.OpenCommandPalette ).Text( "print notes" );

        Assert.Equal( $"{s.Session.Document.ActiveBoard.Name} › Print notes", Rows( s ).Single( row => row.Focused ).Label );

        s.Key( TestKeys.Enter );

        Assert.Equal( page, s.Scene.Id );
    }

    [Fact]
    public void APartOfANameLeavesCommandsFirst( )
    {
        var s = Pages( "Print notes" );
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.OpenCommandPalette ).Text( "print" );

        Assert.NotEqual( "Print notes", Rows( s ).First( row => row.Kind == WidgetKinds.Command ).Label );
    }

    /// <summary>A command run by habit keeps doing what it did, even with a page of the same name.</summary>
    [Fact]
    public void ACommandOfTheSameNameKeepsItsPlace( )
    {
        var s = Pages( "Undo" );
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.OpenCommandPalette ).Text( "undo" );

        Assert.Equal( "Undo", Rows( s ).Single( row => row.Focused ).Label );
        Assert.Equal( "Undo", Rows( s ).First( row => row.Kind == WidgetKinds.Command ).Label );
        Assert.NotEqual( "Pages", Rows( s ).First( ).Detail );
    }

    /// <summary>Two pages of one name: Enter should move you, so the page already shown comes after the other.</summary>
    [Fact]
    public void ThePageShownComesAfterAnotherOfThatName( )
    {
        var s = Pages( "Notes" );
        var named = s.Scene.Id;
        s.Command( CommandNames.PreviousScene );
        s.Command( CommandNames.RenameScene, "Notes" );
        var shown = s.Scene.Id;

        s.Command( CommandNames.OpenCommandPalette ).Text( "Notes" ).Key( TestKeys.Enter );

        Assert.NotEqual( shown, named );
        Assert.Equal( named, s.Scene.Id );
    }

    [Fact]
    public void BackToLastPageFlipsBetweenTwoPages( )
    {
        var s = Scenario.StartCanvas( );
        var first = s.Scene.Id;
        s.Command( CommandNames.NewScene ).Command( CommandNames.NewScene );
        var third = s.Scene.Id;
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.PreviousScene );

        Assert.Equal( first, s.Scene.Id );

        var middle = s.Session.Document.Scenes[1].Id;
        s.Command( CommandNames.BackToLastPage );

        Assert.Equal( middle, s.Scene.Id );

        s.Command( CommandNames.BackToLastPage );

        Assert.Equal( first, s.Scene.Id );
        Assert.NotEqual( third, s.Scene.Id );
    }

    /// <summary>It goes between boards as readily as within one, and adds no undo step.</summary>
    [Fact]
    public void BackToLastPageCrossesBoardsAndAddsNoStep( )
    {
        var s = Scenario.StartCanvas( );
        s.Press( 100, 100 ).Move( 200, 200 ).Release( );
        var page = s.Scene.Id;
        s.Command( CommandNames.SwitchBoard2 );

        Assert.NotEqual( page, s.Scene.Id );

        s.Command( CommandNames.BackToLastPage );

        Assert.Equal( page, s.Scene.Id );
        Assert.Single( s.Session.Histories[page].Undo );
    }

    [Fact]
    public void WithNowhereToGoBackToItIsRefused( )
    {
        var s = Scenario.StartCanvas( );

        Assert.Equal( "No page to go back to", s.App.Availability( CommandNames.BackToLastPage ).Text );
    }

    /// <summary>A page that was deleted is passed over for the one before it.</summary>
    [Fact]
    public void ADeletedPageIsPassedOver( )
    {
        var s = Scenario.StartCanvas( );
        var first = s.Scene.Id;
        s.Command( CommandNames.NewScene );
        var second = s.Scene.Id;
        s.Command( CommandNames.NewScene ).Command( CommandNames.PreviousScene );

        Assert.Equal( second, s.Scene.Id );

        s.Command( CommandNames.PreviousScene ).Command( CommandNames.NextScene ).Command( CommandNames.DeleteScene );
        var shown = s.Scene.Id;

        s.Command( CommandNames.BackToLastPage );

        Assert.NotEqual( second, s.Scene.Id );
        Assert.NotEqual( shown, s.Scene.Id );
        Assert.Equal( first, s.Scene.Id );
    }

    [Fact]
    public void TheEmptyPaletteListsRecentPagesAboveRecentCommands( )
    {
        var s = Pages( "Second", "Third", "Fourth", "Fifth" );
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.OpenCommandPalette );

        var rows = Rows( s );

        Assert.Equal( "Recent pages", rows[0].Label );
        var board = s.Session.Document.ActiveBoard.Name;
        Assert.Equal( [$"{board} › Fifth", $"{board} › Third", $"{board} › Second"], rows.Skip( 1 ).Take( 3 ).Select( row => row.Label ) );
        Assert.NotNull( Thumbnail( s ) );
    }

    [Fact]
    public void EnterOnARecentPageGoesThere( )
    {
        var s = Pages( "Second" );
        var second = s.Scene.Id;
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.OpenCommandPalette ).Key( TestKeys.Enter );

        Assert.Equal( second, s.Scene.Id );
    }

    /// <summary>With only one page used, the palette looks as it always did.</summary>
    [Fact]
    public void WithOnePageTheEmptyPaletteHasNoRecentPages( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.OpenCommandPalette );

        Assert.DoesNotContain( Rows( s ), row => row.Label == "Recent pages" );
        Assert.Null( Thumbnail( s ) );
    }

    /// <summary>Adds a named page after the one shown for each name, ending on the last.</summary>
    private static Scenario Pages( params string[] names )
    {
        var s = Scenario.StartCanvas( );
        foreach ( var name in names )
        {
            s.Command( CommandNames.NewScene ).Command( CommandNames.RenameScene, name );
        }

        return s;
    }

    private static WidgetVisual[] Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );

    private static object? Thumbnail( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<SceneThumbnailVisual>( )
        .FirstOrDefault( );
}
