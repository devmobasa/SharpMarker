using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ExternalCommandTests
{
    [Theory]
    [InlineData( ExternalCommandOrigin.Cli, "From the command line: " )]
    [InlineData( ExternalCommandOrigin.Agent, "From an agent: " )]
    public void HexColourUsesThePaletteValueAndNamesItsOrigin( ExternalCommandOrigin origin, string prefix )
    {
        var app = Create( );

        var result = app.ExecuteExternalCommand( app.Commands.Get( PaletteCommandNames.Colour ), "#ff0000", origin );

        Assert.Null( result.Reason );
        Assert.Equal( new Rgba( 255, 0, 0 ), app.State.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.StartsWith( prefix, app.State.Notices.Text );
    }

    [Fact]
    public void RefusalMatchesThePaletteAvailability( )
    {
        var app = Create( );
        var command = app.Commands.Get( CommandNames.SetSelectionStrokeColor );
        var availability = app.Availability( command.Name, new Rgba( 255, 0, 0 ) );

        var result = app.ExecuteExternalCommand( command, "#ff0000", ExternalCommandOrigin.Cli );

        Assert.False( availability.Available );
        Assert.Equal( availability.Text ?? app.UiText.Refusals.Reasons[availability.Reason], result.Reason );
    }

    [Fact]
    public void InvalidSelectionThicknessReportsTheOverlayRefusal( )
    {
        var scenario = Scenario.Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 300 )
            .Move( 200, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 150, 325 )
            .Release( );

        var app = scenario.App;
        var command = app.Commands.Get( CommandNames.SetSelectionThickness );
        var scene = scenario.Scene;
        Assert.Single( app.State.Selection );

        var result = app.ExecuteExternalCommand( command, "-1", ExternalCommandOrigin.Cli );

        Assert.Equal( ExternalCommandError.Refused, result.Error );
        Assert.Equal( app.UiText.RuntimeNotices.SelectionCannotChangeInCurrentState, result.Reason );
        Assert.Equal( result.Reason, app.State.Notices.Text );
        Assert.Equal( scene, scenario.Scene );
    }

    [Theory]
    [InlineData( "apply_preset_1" )]
    [InlineData( "clear_preset_1" )]
    public void EmptyPresetSlotsHaveTheSameRefusalInTheCatalogueAndDispatch( string name )
    {
        var app = Create( );
        var command = app.Commands.Get( name );

        var listed = app.ExternalCommandRefusal( name );
        var result = app.ExecuteExternalCommand( command, null, ExternalCommandOrigin.Cli );

        Assert.NotNull( listed );
        Assert.Equal( ExternalCommandError.Refused, result.Error );
        Assert.Equal( listed, result.Reason );
    }

    [Theory]
    [InlineData( "second-id", "second-id" )]
    [InlineData( "second", "second-id" )]
    [InlineData( "nd-id", "second-id" )]
    [InlineData( "2", "second-id" )]
    public void ATargetMatchesByIdLabelSuffixOrOneBasedPosition( string selector, string id )
    {
        CommandTarget[] targets = [new( "first-id", "First", 10 ), new( "second-id", "Second", 20 )];

        var matched = CommandArguments.MatchTargets( targets, selector );

        Assert.Equal( id, Assert.Single( matched ).Id );
    }

    [Fact]
    public void TargetMatchesReturnEveryCandidateAndMissingTargetsReturnNone( )
    {
        CommandTarget[] targets = [new( "one-id", "Same", 10 ), new( "two-id", "Same", 20 )];

        Assert.Equal( targets, CommandArguments.MatchTargets( targets, "same" ) );
        Assert.Equal( targets, CommandArguments.MatchTargets( targets, "-id" ) );
        Assert.Empty( CommandArguments.MatchTargets( targets, "3" ) );
        Assert.Empty( CommandArguments.MatchTargets( targets, "" ) );
    }

    [Fact]
    public void AValueCanSelectABoardInPaletteOrder( )
    {
        var app = Create( );
        var expected = app.State.Session.Document.ListedBoards( ).ElementAt( 1 ).Id;

        var result = app.ExecuteExternalCommand( app.Commands.Get( PaletteCommandNames.Board ), "2", ExternalCommandOrigin.Cli );

        Assert.Null( result.Reason );
        Assert.Equal( expected, app.State.Session.Document.ActiveBoard.Id );
    }

    [Fact]
    public void AShortenedNumericIdCanMatchWhenItIsOutsideThePositionRange( )
    {
        CommandTarget[] targets = [new( "abbdf77", "First", 10 )];

        var matched = CommandArguments.MatchTargets( targets, "77" );

        Assert.Equal( targets, matched );
    }

    [Fact]
    public void NumericTargetsCollectDistinctPositionLabelAndSuffixMatches( )
    {
        var suffix = new CommandTarget( "board-id-ending-2", "Suffix", 10 );
        var position = new CommandTarget( "second-id", "2", 20 );
        var label = new CommandTarget( "third-id", "2", 30 );
        var exact = new CommandTarget( "2", "Full ID", 40 );
        CommandTarget[] targets = [suffix, position, label, label];

        var ambiguous = CommandArguments.MatchTargets( targets, "2" );
        var authoritative = CommandArguments.MatchTargets( [.. targets, exact], "2" );

        Assert.Equal( [suffix, position, label], ambiguous );
        Assert.Equal( exact, Assert.Single( authoritative ) );
    }

    [Fact]
    public void ARecentSessionSharingTheCurrentLabelRemainsASeparateTarget( )
    {
        var app = Create( );
        var other = Guid.NewGuid( );
        app.ConfigureSessions( new( "Talk", FileOperationsAvailable: true,
            Recent: [new( "Talk", "/sessions/other.wayscriber" ) { Id = other }] )
        { ActiveToken = "/sessions/current.wayscriber" } );

        var result = app.ExecuteExternalCommand( app.Commands.Get( PaletteCommandNames.Session ), "Talk", ExternalCommandOrigin.Cli );

        Assert.Equal( ExternalCommandError.MatchedSeveral, result.Error );
        Assert.Equal( ["/sessions/current.wayscriber", other.ToString( )], result.Candidates!.Select( candidate => candidate.Id ) );
    }

    private static InteractionController Create( ) => new( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );

    [Fact]
    public void ExplicitReplyLanguageAppliesToAvailabilityAndModalRefusals( )
    {
        var app = Create( );
        var chinese = UiText.SimplifiedChinese;
        var selection = app.Commands.Get( CommandNames.SetSelectionStrokeColor );
        var freeze = app.Commands.Get( CommandNames.ToggleFreeze );

        var unavailable = app.ExecuteExternalCommand( selection, "#ff0000", ExternalCommandOrigin.Cli, chinese );
        app.Execute( CommandNames.OpenCommandPalette );
        var blocked = app.ExecuteExternalCommand( freeze, null, ExternalCommandOrigin.Cli, chinese );

        Assert.Equal( app.ExternalCommandRefusal( selection.Name, chinese ), unavailable.Reason );
        Assert.NotEqual( app.ExternalCommandRefusal( selection.Name ), unavailable.Reason );
        Assert.Equal( chinese.CommandPanel.CloseTheCommandPaletteFirst, blocked.Reason );
        Assert.Same( UiText.English, app.UiText );
    }

    [Theory]
    [InlineData( CommandNames.RenameScene, "rename" )]
    [InlineData( CommandNames.RenameBoard, "rename-board" )]
    public void RenameAcceptsTextOrOpensItsPrompt( string name, string prompt )
    {
        var app = Create( );
        var command = app.Commands.Get( name );

        var rename = app.ExecuteExternalCommand( command, "Review", ExternalCommandOrigin.Cli );
        var ask = app.ExecuteExternalCommand( command, null, ExternalCommandOrigin.Cli );

        Assert.Null( rename.Reason );
        Assert.Null( ask.Reason );
        var document = app.State.Session.Document;
        Assert.Equal( "Review", name == CommandNames.RenameScene ? document.Active.Name : document.ActiveBoard.Name );
        Assert.Contains( app.Build( ), node => node.Key.Owner == prompt );
    }

    [Theory]
    [InlineData( CommandNames.RenameScene, true )]
    [InlineData( CommandNames.RenameScene, false )]
    [InlineData( CommandNames.RenameBoard, true )]
    [InlineData( CommandNames.RenameBoard, false )]
    public void RenameRefusesBlankAndOverlengthNames( string name, bool blank )
    {
        var app = Create( );
        var command = app.Commands.Get( name );
        var document = app.State.Session.Document;
        var argument = blank ? "   " : new string( 'x', 65 );
        var replyText = UiText.SimplifiedChinese;

        var result = app.ExecuteExternalCommand( command, argument, ExternalCommandOrigin.Cli, replyText );

        Assert.Equal( ExternalCommandError.Refused, result.Error );
        Assert.Equal( replyText.Prompt.NameLengthLimit, result.Reason );
        Assert.Equal( app.UiText.Prompt.NameLengthLimit, app.State.Notices.Text );
        Assert.Same( document, app.State.Session.Document );
    }
}
