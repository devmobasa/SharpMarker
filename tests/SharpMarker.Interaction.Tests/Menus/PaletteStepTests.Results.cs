using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests
{
    [Theory]
    [InlineData( "Lecture board", "Lecture board" )]
    [InlineData( "Lecture page", "Lecture board › Lecture page" )]
    [InlineData( "Lecture ink", "Lecture ink" )]
    [InlineData( "Preset 1", "Apply preset 1" )]
    [InlineData( "#FF0000", "Colour: Red · #FF0000" )]
    [InlineData( "Lecture session", "Lecture session" )]
    [InlineData( "Lecture Sans", "Lecture Sans" )]
    [InlineData( "Lecture profile", "Lecture profile" )]
    [InlineData( "Lecture paper", "Lecture paper" )]
    [InlineData( "Advanced", "Advanced" )]
    [InlineData( "Board 1 page 1", "Lecture board › Lecture page" )]
    public void EveryResultKindIsSearchableByItsNameOrNumber( string query, string expected )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( query );
        Assert.Contains( Rows( s ), row => row.Label == expected && row.Kind == WidgetKinds.Command );
    }

    /// <summary>Two boards can both have a "Page 1": each page is named after its board, and the board shown lists its pages first.</summary>
    [Fact]
    public void PagesNameTheirBoardFirstAndTheShownBoardListsFirst( )
    {
        var s = Ready( )
            .Command( CommandNames.NewScene );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( PaletteCommandNames.Page ).Label )
            .Key( TestKeys.Enter );

        var pages = Rows( s )
            .Where( row => row.Kind == WidgetKinds.Command )
            .ToArray( );
        Assert.All( pages[..2], row => Assert.StartsWith( "Lecture board › ", row.Label, StringComparison.Ordinal ) );
        Assert.NotEmpty( pages[2..] );
        Assert.All( pages[2..], row => Assert.DoesNotContain( "Lecture board", row.Label, StringComparison.Ordinal ) );
        Assert.All( pages, row => Assert.Contains( " › ", row.Label, StringComparison.Ordinal ) );
        Assert.All( pages, row => Assert.Null( row.Detail ) );
    }

    [Fact]
    public void SearchGroupsCapPagesAtFiveAndAllContinuesInPlace( )
    {
        var s = Ready( );
        for ( var index = 2; index <= 8; index++ )
        {
            s
                .Command( CommandNames.NewScene )
                .Command( CommandNames.RenameScene, "Lecture page " + index );
        }

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Lecture page" );
        var rows = Rows( s );
        Assert.Contains( rows, row => row.Kind == WidgetKinds.SectionHeader && row.Label == "Pages" );
        Assert.Equal( 5, rows.Count( row => row.Label.StartsWith( "Lecture board › Lecture page", StringComparison.Ordinal ) ) );
        var all = RowNode( s, "All 8 pages ›" ).Bounds.Center;
        s
            .Press( all.X, all.Y )
            .Release( );
        Assert.NotNull( Chip( s ) );
        Assert.Equal( "Lecture page", Query( s ).Label );
        Assert.Equal( 8, Rows( s ).Count( row => row.Label.StartsWith( "Lecture board › Lecture page", StringComparison.Ordinal ) ) );
        Assert.Equal( 8, Rows( s ).Count( row => row.Kind == WidgetKinds.Command ) );
    }

    [Fact]
    public void AQuickColourListedAsACommandIsNotRepeatedAmongTheColours( )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "colour red" );

        var labels = Rows( s )
            .Select( row => row.Label )
            .ToArray( );

        Assert.Contains( "Colour: Red", labels );
        Assert.DoesNotContain( "Colour: Red · #FF0000", labels );
    }

    [Theory]
    [InlineData( "color red" )]
    [InlineData( "colour red" )]
    public void AStepFindsEitherSpelling( string query )
    {
        var s = Step( PaletteCommandNames.Colour )
            .Text( query );

        Assert.Equal( "Colour: Red · #FF0000", Focused( s ).Label );
    }

    [Theory]
    [InlineData( PaletteCommandNames.Colour, "#FF8800", "Use #FF8800" )]
    [InlineData( PaletteCommandNames.Board, "New lecture", "New board ‘New lecture’" )]
    [InlineData( PaletteCommandNames.Session, "New lecture", "New session ‘New lecture’" )]
    public void AnUnmatchedQueryOffersTheSupportedCreateAction( string command, string query, string label )
    {
        var s = Step( command )
            .Text( query );
        Assert.Equal( label, Focused( s ).Label );
        s.Key( TestKeys.Enter );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        if ( command == PaletteCommandNames.Colour )
        {
            Assert.Equal( "#FF8800", s.Session.Tools.StyleFor( Tool.Pen ).Stroke.ToHex( ) );
        }
        else if ( command == PaletteCommandNames.Board )
        {
            Assert.Equal( "New lecture", s.Session.Document.ActiveBoard.Name );
        }
        else
        {
            var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
            Assert.Equal( SessionFileAction.New, request.Action );
            Assert.Equal( "New lecture", request.Target );
        }
    }

    [Theory]
    [InlineData( PaletteCommandNames.Motion, "Allow motion" )]
    [InlineData( PaletteCommandNames.Landing, "Turn off palette landing" )]
    [InlineData( PaletteCommandNames.Notices, "Turn off palette notices" )]
    public void SettingCommandsChangeTheirNextActionAndSaveOnce( string command, string nextLabel )
    {
        var s = Ready( );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( command ).Label )
            .Key( TestKeys.Enter );

        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( nextLabel );
        Assert.Contains( Rows( s ), row => row.Label == nextLabel );
    }

    [Fact]
    public void ShowInSettingsCarriesTheFieldTargetAndDropsThePreview( )
    {
        var s = Step( PaletteCommandNames.Theme )
            .Key( TestKeys.End );

        Assert.True( s.App.LightChrome );
        s.Key( TestKeys.CtrlComma );
        Assert.False( s.App.LightChrome );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( new( "ui", "theme" ), launch.Field );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Fact]
    public void ASelectedShapeGetsTheColourPreviewAndOneUndoStepOnConfirmation( )
    {
        var s = Selected( );
        var before = s.Session;
        var depth = s.UndoCount;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Colour…" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.End );

        Assert.Same( before, s.Session );
        Assert.NotNull( s.App.State.Preview );
        Assert.Equal( "#0000FF", s.App.State.Preview!.Shapes[0].Style.Stroke.ToHex( ) );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.Preview );
        Assert.Same( before, s.Session );
        s.Key( TestKeys.Escape );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Colour…" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Equal( "#0000FF", s.Scene.Shapes[0].Style.Stroke.ToHex( ) );
        Assert.Equal( depth + 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( before.Document.Active.Shapes, s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "Lecture board", false )]
    [InlineData( "Lecture page", true )]
    public void NamedNavigationResultsSwitchToTheTargetAcrossBoards( string query, bool page )
    {
        var s = Ready( );
        var targetBoard = s.Session.Document.ActiveBoard.Id;
        var targetPage = s.Scene.Id;
        s.Command( CommandNames.NewBoard, BoardTemplates.Blackboard with { Name = "Other board" } );
        Assert.NotEqual( targetBoard, s.Session.Document.ActiveBoard.Id );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( query )
            .Key( TestKeys.Enter );

        Assert.Equal( targetBoard, s.Session.Document.ActiveBoard.Id );
        if ( page )
        {
            Assert.Equal( targetPage, s.Scene.Id );
        }

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void ARecentSessionResultSubmitsItsCatalogueTokenExactlyOnce( )
    {
        var s = Ready( );
        var document = s.Session.Document;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Lecture session" )
            .Key( TestKeys.Enter );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Open, request.Action );
        Assert.Equal( "lecture-session", request.Target );
        Assert.Same( document, request.Snapshot.Document );
    }

    [Fact]
    public void ACustomProfileResultConfirmsTheExistingChoiceForThisRun( )
    {
        var s = Ready( );
        var config = s.App.State.Config;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Lecture profile" )
            .Key( TestKeys.Enter );

        Assert.Equal( "lecture", s.App.State.RenderProfileId );
        Assert.Same( config, s.App.State.Config );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Fact]
    public void SelectionActionsComeBeforeTheOtherSearchGroups( )
    {
        var s = Selected( )
            .Command( CommandNames.OpenCommandPalette );
        Assert.Equal( "Selection", Rows( s )[0].Label );
    }

    private static Scenario Selected( )
    {
        var s = Ready( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 300 )
            .Move( 200, 350 )
            .Release( );
        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 150, 325 )
            .Release( );
        Assert.Single( s.App.State.Selection );
        s.Effects.Clear( );

        return s;
    }
}
