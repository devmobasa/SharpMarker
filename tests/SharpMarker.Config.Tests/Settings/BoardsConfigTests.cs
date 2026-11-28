using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>The boards section: the most boards a session holds, and templates, each kept or reported on its own.</summary>
public sealed class BoardsConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-boards-config-" ).FullName;

    [Theory]
    [InlineData( 1, 3 )]
    [InlineData( 24, 24 )]
    [InlineData( 500, 99 )]
    public void TheMostBoardsStaysBetweenTheBuiltInsAndNinetyNine( int configured, int expected )
    {
        Assert.Equal( expected, new BoardsConfig { MaxCount = configured }.Normalize( )
            .MaxCount );
    }

    [Theory]
    [InlineData( " Kanban ", "kanban" )]
    [InlineData( "bad id", null )]
    [InlineData( "  ", null )]
    public void TheStartBoardIsABoardIdOrNone( string start, string? expected )
    {
        Assert.Equal( expected, new BoardsConfig { Start = start }.Normalize( )
            .Start );
    }

    /// <summary>
    /// A template that cannot be used, or repeats an id, is reported by its place and left out; the others are kept, their fields read as any
    /// other keys are, in any case, with an unknown one reported and skipped.
    /// </summary>
    /// <summary>A template that cannot be used says why, the first thing wrong, as structured data; one that can says nothing.</summary>
    [Theory]
    [InlineData( "kanban", "Kanban", null, "grid", null )]
    [InlineData( "Kan ban", "Kanban", null, "grid", BoardTemplateProblem.InvalidId )]
    [InlineData( "kanban", " ", null, "grid", BoardTemplateProblem.InvalidName )]
    [InlineData( "kanban", "Kanban", "blue", "grid", BoardTemplateProblem.InvalidColor )]
    [InlineData( "kanban", "Kanban", null, "hexagons", BoardTemplateProblem.UnknownPaper )]
    [InlineData( "overlay", "Desktop", null, "grid", BoardTemplateProblem.InvalidDesktopBoard )]
    public void ATemplateThatCannotBeUsedSaysWhy( string id, string name, string? color, string paper, BoardTemplateProblem? problem )
    {
        var template = new BoardTemplateConfig
        {
            Id = id,
            Name = name,
            Color = color,
            Paper = paper
        };

        Assert.Equal( (problem, problem is null), (template.Problem( ), template.IsValid) );
    }

    /// <summary>A board the desktop shows through, such as the live desktop, keeps the user's pen, so a pen colour needs a board colour.</summary>
    [Theory]
    [InlineData( "overlay", null, BoardTemplateProblem.PenNeedsBoardColor )]
    [InlineData( "kanban", null, BoardTemplateProblem.PenNeedsBoardColor )]
    [InlineData( "kanban", "#203040", null )]
    public void APenColourNeedsABoardColour( string id, string? color, BoardTemplateProblem? problem )
    {
        var template = new BoardTemplateConfig
        {
            Id = id,
            Name = "Board",
            Color = color,
            PenColor = "#ffffff"
        };

        Assert.Equal( problem, template.Problem( ) );
    }

    [Fact]
    public void EachTemplateIsKeptOrReportedOnItsOwn( )
    {
        var result = Load( """
                           {"boards":{"templates":[
                             {"id":"kanban","name":" Kanban ","color":"#FDF6E3","paper":"Grid","spacing":32,"pinned":true},
                             {"id":"Bad Id","name":"Bad"},
                             {"id":"kanban","name":"Again"},
                             {"id":"dots","name":"Dots","paper":"stars"},
                             {"id":"overlay","name":"Desk","color":"#000000"},
                             {"id":"overlay","name":"Desktop"},
                             {"id":"loose","name":"Loose","unknown":1},
                             {"Id":"alias","NAME":"Alias"}
                           ]}}
                           """ );

        Assert.Equal( [
            new ConfigIssue( "", SettingsError.InvalidValue, "boards.templates.1" ),
            new ConfigIssue( "", SettingsError.DuplicateKey, "boards.templates.2" ),
            new ConfigIssue( "", SettingsError.InvalidValue, "boards.templates.3" ),
            new ConfigIssue( "", SettingsError.InvalidValue, "boards.templates.4" ),
            new ConfigIssue( "", SettingsError.UnknownKey, "boards.templates.6.unknown" ),
            new ConfigIssue( "", SettingsError.KeyAlias, "boards.templates.7.id" ),
            new ConfigIssue( "", SettingsError.KeyAlias, "boards.templates.7.name" )
        ], result.Issues.Select( issue => issue with { Path = "" } ) );

        Assert.Equal( ["kanban", "overlay", "loose", "alias"], result.Config.Boards.Templates.Select( template => template.Id ) );
        var kanban = result.Config.Boards.Templates[0];
        Assert.Equal( ("Kanban", "#fdf6e3", "grid", 32, true), (kanban.Name, kanban.Color, kanban.Paper, kanban.Spacing, kanban.Pinned) );
    }

    /// <summary>A template is written back as it was read, without what is worked out from it.</summary>
    [Fact]
    public void ATemplateIsWrittenWithoutWhatIsWorkedOutFromIt( )
    {
        var config = new AppConfig { Boards = new( ) { Templates = [new( ) { Id = "kanban", Name = "Kanban" }] } };

        var json = System.Text.Json.JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );

        Assert.Contains( "\"kanban\"", json, StringComparison.Ordinal );
        Assert.DoesNotContain( "isValid", json, StringComparison.Ordinal );
    }

    private ConfigLoadResult Load( string json )
    {
        var store = new ConfigurationStore( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root,
            Path.Combine( _root, "data" ) ) );

        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );

        return store.Load( );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
