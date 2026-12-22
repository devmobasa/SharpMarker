namespace SharpMarker.Config.Tests;

/// <summary>A board template or colour profile that cannot be used stays in the file as written, whoever saves and however the save is written.</summary>
public sealed class UnusableEntryTests : IDisposable
{
    private const string BadTemplate = """{"id":"notes", /* mine */ "name":"Notes","paper":"stars","future":[1, 2]}""";

    private const string BadProfile = """{ "id": "sunset", "name": "Sunset", "mappings": [ {"from": "#ff00", "to": "#00ff00"} ] }""";

    private const string BadMappings = """{ "id": "dawn", "mappings": [ {"from": 5, "to": "#00ff00"} ] }""";

    private const string Repeated = """{"id":"ocean","name":"Ocean again"}""";

    private const string Original = $$"""
                                      {
                                        "drawing": { "defaultThickness": 5 },
                                        "boards": { "templates": [
                                          {{BadTemplate}}, // broken
                                          {"id":"kanban","name":"Kanban"},
                                          {"id":"lined","name":"Lined"}
                                        ] },
                                        "renderProfiles": { "active": "ocean", "profiles": [
                                          {{BadProfile}},
                                          {"id":"ocean","name":"Ocean"},
                                          {{BadMappings}},
                                          {{Repeated}}
                                        ] }
                                      }
                                      """;

    private static readonly string[] UnusableTexts = [BadTemplate, BadProfile, BadMappings, Repeated];

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-unusable-entry-" ).FullName;

    private readonly ConfigurationStore _store;

    public UnusableEntryTests( )
    {
        _store = new( AppPaths.ForProfile( _root ) );
        Directory.CreateDirectory( Path.GetDirectoryName( _store.WritePath )! );
        File.WriteAllText( _store.WritePath, Original );
    }

    private string Written => File.ReadAllText( _store.WritePath );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ASaveOfAnotherSectionKeepsEveryByteOfTheEntries( bool overlay )
    {
        await SaveAsync( config => config with { Drawing = config.Drawing with { DefaultThickness = 7 } }, overlay );

        Assert.Equal( Original.Replace( "\"defaultThickness\": 5", "\"defaultThickness\": 7", StringComparison.Ordinal ), Written );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ASaveOfTheSameListsKeepsTheEntries( bool overlay )
    {
        await SaveAsync( config => config with
        {
            Boards = config.Boards with { Templates = [config.Boards.Templates[1], new( ) { Id = "added", Name = "Added" }] },
            RenderProfiles = config.RenderProfiles with { Profiles = [.. config.RenderProfiles.Profiles, new( ) { Id = "added", Name = "Added" }] }
        }, overlay );

        AssertKept( UnusableTexts );
        var saved = _store.Load( ).Config;
        Assert.Equal( ["lined", "added"], saved.Boards.Templates.Select( template => template.Id ) );
        Assert.Equal( ["ocean", "added"], saved.RenderProfiles.Profiles.Select( profile => profile.Id ) );
    }

    /// <summary>A new order of the entries cannot be spliced into the file, which is then written anew.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ACompleteRewriteKeepsTheEntries( bool overlay )
    {
        await SaveAsync( config => config with
        {
            Boards = config.Boards with { Templates = [config.Boards.Templates[1], config.Boards.Templates[0]] }
        }, overlay );

        AssertKept( UnusableTexts );
        Assert.Equal( ["lined", "kanban"], _store.Load( ).Config.Boards.Templates.Select( template => template.Id ) );

        var rewritten = Written;
        await SaveAsync( config => config, overlay );
        Assert.Equal( rewritten, Written );
    }

    [Fact]
    public async Task ACompleteRewriteFillsAListThatIsEmptyOtherwise( )
    {
        File.WriteAllText( _store.WritePath, $$$"""{"keybindings":{"tool.line":["L"],"tool.pen":["P"]},"boards":{"templates":[{{{BadTemplate}}}]}}""" );
        await SaveAsync( config => config with { KeybindingOrder = [new( "tool.pen" ), new( "tool.line" )] }, overlay: false );

        AssertKept( BadTemplate );
        Assert.Empty( _store.Load( ).Config.Boards.Templates );
    }

    /// <summary>An entry that repeats an id belongs to it, so deleting the board or profile does not bring the repeated one to life.</summary>
    [Fact]
    public async Task DeletingAProfileDeletesTheEntriesThatRepeatIt( )
    {
        await SaveAsync( config => config with { RenderProfiles = new( ) }, overlay: false );

        AssertKept( BadTemplate, BadProfile, BadMappings );
        Assert.DoesNotContain( Repeated, Written, StringComparison.Ordinal );
        Assert.Empty( _store.Load( ).Config.RenderProfiles.Profiles );
    }

    [Fact]
    public async Task AnEntryCorrectedInTheFileIsUsed( )
    {
        File.WriteAllText( _store.WritePath, Original.Replace( "#ff00\"", "#ff0000\"", StringComparison.Ordinal ) );
        await SaveAsync( config => config with { Drawing = config.Drawing with { DefaultThickness = 7 } }, overlay: false );

        Assert.Equal( ["sunset", "ocean"], _store.Load( ).Config.RenderProfiles.Profiles.Select( profile => profile.Id ) );
    }

    [Fact]
    public async Task TheDocumentRemembersWhatItCouldNotUseThroughEditsAndSaves( )
    {
        File.WriteAllText( _store.WritePath, Original.Replace( ": 5 }", ": \"thick\" }", StringComparison.Ordinal ) );
        var document = new ConfigurationDocument( _store );
        await document.LoadAsync( );
        AssertUnused( document, ["drawing.defaultThickness"] );

        document.Update( config => config with { Drawing = config.Drawing with { FontSize = 31 } } );
        Assert.Equal( DocumentStatusKind.Unsaved, document.StatusInfo.Kind );
        AssertUnused( document, ["drawing.defaultThickness"] );

        Assert.True( await document.SaveAsync( ) );
        AssertUnused( document, [] );

        await document.ReloadAsync( );
        AssertUnused( document, [] );
    }

    [Fact]
    public async Task ARestoredDraftAndAFollowedFileKeepWhatCouldNotBeUsed( )
    {
        var document = new ConfigurationDocument( _store );
        await document.LoadAsync( );
        document.Update( config => config with { Drawing = config.Drawing with { FontSize = 31 } } );
        var draft = document.Unsaved!;

        var next = new ConfigurationDocument( _store );
        await next.LoadAsync( );
        Assert.True( await next.RestoreAsync( draft ) );
        AssertUnused( next, [] );

        // Another program changes the file under the restored edits, and then again once they are discarded.
        File.WriteAllText( _store.WritePath, Original.Replace( ": 5 }", ": \"thick\" }", StringComparison.Ordinal ) );
        Assert.False( await next.FollowAsync( ) );
        AssertUnused( next, ["drawing.defaultThickness"] );
        Assert.True( await next.SaveAsync( overwrite: true ) );
        Assert.Equal( 31, _store.Load( ).Config.Drawing.FontSize );
        AssertKept( UnusableTexts );
        AssertUnused( next, [] );

        File.WriteAllText( _store.WritePath, Original );
        Assert.True( await next.FollowAsync( ) );
        AssertUnused( next, [] );
    }

    private async Task SaveAsync( Func<AppConfig, AppConfig> change, bool overlay )
    {
        if ( overlay )
        {
            var live = new LiveConfiguration( _store, _store.Load( ) );

            Assert.True( live.PrepareSave( change( live.Snapshot.Config ) )( ).Success );

            return;
        }

        var document = new ConfigurationDocument( _store );
        await document.LoadAsync( );
        document.Update( change );

        Assert.True( await document.SaveAsync( ) );
    }

    private static void AssertUnused( ConfigurationDocument document, string[] values )
    {
        Assert.Equal( values, document.UnusedValues.Select( issue => issue.Key ) );
        Assert.Equal(
            ["boards.templates.0", "renderProfiles.profiles.0", "renderProfiles.profiles.2", "renderProfiles.profiles.3"],
            document.UnusedEntries.Select( issue => issue.Key ) );
    }

    private void AssertKept( params string[] entries )
    {
        foreach ( var entry in entries )
        {
            Assert.Contains( entry, Written, StringComparison.Ordinal );
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
