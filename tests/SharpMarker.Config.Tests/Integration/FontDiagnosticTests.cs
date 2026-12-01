using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class FontDiagnosticTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-font-diagnostics-" );

    private readonly FontCatalog _fonts = new( [] );

    [Theory]
    [InlineData( "[\"Sans\",\"\",\"sans\",\"Missing face\"]", "drawing.fontCycle.3", "Sans|Missing face" )]
    [InlineData( "[null,\" \",\"Sans\",\" sans \",\" Missing face \"]", "drawing.fontCycle.4", "Sans|Missing face" )]
    [InlineData( "[\"Sans\",\"Missing face\",\"\",\"missing FACE\"]", "drawing.fontCycle.1", "Sans|Missing face" )]
    public void DelayedAndRepeatedValidationUseTheFirstAuthoredIndex( string cycle, string key, string normalized )
    {
        var store = Store( cycle );
        var loaded = store.Load( );
        var unavailable = new FontCatalog( [], "Unavailable" ).Validate( loaded );
        Assert.Equal( SettingsError.FontCatalogUnavailable, Assert.Single( unavailable.Issues )
            .Error );

        var live = new LiveConfiguration( store, unavailable );
        live.ValidateFonts( _fonts );
        live.ValidateFonts( _fonts );
        Assert.Equal( new ConfigIssue( store.WritePath, SettingsError.UnknownFont, key ), Assert.Single( live.Snapshot.Issues ) );
        Assert.Equal( "Sans", live.Snapshot.Config.Drawing.FontFamily );
        Assert.Equal( normalized, string.Join( '|', live.Snapshot.Config.Drawing.FontCycle ) );
    }

    [Fact]
    public void FallbackFileDiagnosticsKeepTheReadFilesPathAndAuthoredIndices( )
    {
        var primary = Store( "[\"Sans\",\"\",\"sans\",\"Missing face\"]" );
        var custom = Path.Combine( _root.FullName, "broken.json" );
        File.WriteAllText( custom, "{ broken" );
        var loaded = _fonts.Validate( new ConfigurationStore( Paths( ), custom ).Load( ) );
        Assert.Contains( new ConfigIssue( custom, SettingsError.InvalidJson ), loaded.Issues );
        Assert.Contains( new ConfigIssue( primary.WritePath, SettingsError.UnknownFont, "drawing.fontCycle.3" ), loaded.Issues );
    }

    [Fact]
    public void AnAcceptedSaveReplacesAuthoredIndicesWithTheWrittenIndices( )
    {
        var store = Store( "[\"Sans\",\"\",\"sans\",\"Missing face\"]" );
        var live = new LiveConfiguration( store, store.Load( ) );
        live.ValidateFonts( _fonts );
        Assert.Equal( "drawing.fontCycle.3", Assert.Single( live.Snapshot.Issues )
            .Key );

        var saved = live
            .PrepareSave( live.Snapshot.Config )( );

        Assert.True( saved.Success );
        live.AcceptSave( live.Snapshot.Config, saved );
        live.ValidateFonts( _fonts );
        Assert.Equal( "drawing.fontCycle.1", Assert.Single( live.Snapshot.Issues )
            .Key );

        var reloaded = _fonts.Validate( store.Load( ) );
        Assert.Equal( live.Snapshot.Issues, reloaded.Issues );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task SettingsDistinguishesFileLocationsFromTheEditableListAndRefreshesAfterSave( )
    {
        var store = Store( "[\"Sans\",\"\",\"sans\",\"Wayscriber missing test font 8109\"]" );
        var document = new ConfigurationDocument( store );
        await document.LoadAsync( );
        Assert.Contains( "drawing.fontCycle.3: UnknownFont", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.Equal( "drawing.fontCycle.1", Assert.Single( document.FontIssues )
            .Key );

        Assert.True( await document.SaveAsync( ) );
        Assert.True( await document.ReloadAsync( ) );
        Assert.Contains( "drawing.fontCycle.1: UnknownFont", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
    }

    private AppPaths Paths( ) => new( _root.FullName, _root.FullName, _root.FullName, _root.FullName );

    private ConfigurationStore Store( string cycle )
    {
        var store = new ConfigurationStore( Paths( ) );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"drawing\":{\"fontFamily\":\" \",\"fontCycle\":" + cycle + "}}" );

        return store;
    }

    public void Dispose( ) => _root.Delete( true );
}
