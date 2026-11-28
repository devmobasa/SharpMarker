using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Rendering;
using SharpMarker.Services.Styles;

namespace SharpMarker.App.Tests;

public sealed class StyleLibrarySyncTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-style-sync-" );

    private readonly SkiaTextLayoutEngine _text = new( );

    private readonly StyleLibraryStore _store;

    private readonly StyleLibraryStore _settings;

    private readonly InteractionController _controller;

    private readonly StyleLibrarySync _sync;

    public StyleLibrarySyncTests( )
    {
        var path = Path.Combine( _root.FullName, "styles.json" );
        _store = new( path );
        _settings = new( path );
        _controller = new( new AppConfig( ), TimeProvider.System, _text, new( 320, 200 ) );
        _sync = new( _store, _controller, ( message, _, current ) => _controller.ShowDecision(
            new( DecisionKind.StyleLibrary, message.ToString( ), message, DecisionResolution.Presets ), current ) );
    }

    public void Dispose( ) => _root.Delete( true );

    private static StyleLibrary WithPalette( string name ) => StyleLibrary.BuiltIns with
    {
        Palettes = StyleLibrary.BuiltIns.Palettes.Add( new ColorPalette( name, [new Rgba( 1, 2, 3 )] ) )
    };

    private string[] PaletteNames => [.. _controller.State.StyleLibrary.Palettes.Select( palette => palette.Name )];

    [Fact]
    public void AnExternalChangeIsApplied( )
    {
        _sync.Start( );
        Assert.True( _settings.Save( WithPalette( "Deck" ) ).Success );

        _sync.Changed( _store.Load( ) );

        Assert.Contains( "Deck", PaletteNames );
    }

    [Fact]
    public void AnExternalChangeThatLeavesTheLibraryTheSameIsNotApplied( )
    {
        _sync.Start( );
        Assert.True( _settings.Save( StyleLibrary.BuiltIns ).Success );
        _controller.ConfigureStyles( _controller.State.StyleLibrary.Presets, [new ColorPalette( "Sentinel", [new Rgba( 5, 5, 5 )] )] );

        _sync.Changed( _store.Load( ) );

        Assert.Equal( ["Sentinel"], PaletteNames );
    }

    [Fact]
    public void TheAppsOwnWriteIsIgnored( )
    {
        _sync.Start( );
        var epoch = _sync.Epoch;
        Assert.True( _sync.Save( WithPalette( "Mine" ), epoch ).Success );
        _controller.ConfigureStyles( _controller.State.StyleLibrary.Presets, [new ColorPalette( "Sentinel", [new Rgba( 5, 5, 5 )] )] );

        _sync.Changed( _store.Load( ) );

        Assert.Equal( ["Sentinel"], PaletteNames );
        Assert.Equal( epoch, _sync.Epoch );
    }

    [Fact]
    public void TheAppsOwnWriteSeenBeforeItsSaveReturnsDoesNotMakeTheNextSaveStale( )
    {
        _sync.Start( );
        var epoch = _sync.Epoch;
        var mine = WithPalette( "Mine" );
        _controller.ConfigureStyles( mine.Presets, mine.Palettes, mine.Slots );
        Assert.True( _settings.Save( mine ).Success );

        _sync.Changed( _store.Load( ) );

        Assert.Equal( epoch, _sync.Epoch );
        Assert.True( _sync.Save( WithPalette( "Next" ), epoch ).Success );
    }

    [Fact]
    public void ANewerQueuedEditSurvivesTheWatcherSeeingAnEarlierOwnWrite( )
    {
        _sync.Start( );
        var epoch = _sync.Epoch;
        var first = WithPalette( "First" );
        var second = WithPalette( "Second" );
        _sync.Register( first );
        Assert.True( _settings.Save( first ).Success );
        _controller.ConfigureStyles( second.Presets, second.Palettes, second.Slots );
        _sync.Register( second );

        _sync.Changed( _store.Load( ) );

        Assert.Contains( "Second", PaletteNames );
        Assert.DoesNotContain( "First", PaletteNames );
        Assert.Equal( epoch, _sync.Epoch );
        Assert.True( _sync.Save( second, epoch ).Success );
    }

    [Fact]
    public void AStaleWatcherReadOfAnEarlierOwnWriteIsIgnoredAfterALaterOwnWrite( )
    {
        _sync.Start( );
        var epoch = _sync.Epoch;
        var first = WithPalette( "First" );
        var second = WithPalette( "Second" );
        var firstToken = _sync.Register( first );
        Assert.True( _sync.Save( first, epoch, firstToken ).Success );
        var stale = _store.Load( );
        var secondToken = _sync.Register( second );
        Assert.True( _sync.Save( second, epoch, secondToken ).Success );
        _controller.ConfigureStyles( second.Presets, second.Palettes, second.Slots );

        _sync.Changed( stale );

        Assert.Contains( "Second", PaletteNames );
        Assert.DoesNotContain( "First", PaletteNames );
        Assert.Equal( epoch, _sync.Epoch );
        Assert.True( _sync.Save( WithPalette( "Third" ), epoch ).Success );
    }

    [Fact]
    public void APendingOwnWriteIsForgottenOnceItsSaveReturns( )
    {
        _sync.Start( );
        var epoch = _sync.Epoch;
        var mine = WithPalette( "Mine" );
        var token = _sync.Register( mine );
        Assert.True( _sync.Save( mine, epoch, token ).Success );
        Assert.True( _settings.Save( WithPalette( "Other" ) ).Success );
        _sync.Changed( _store.Load( ) );
        Assert.True( _settings.Save( mine ).Success );

        _sync.Changed( _store.Load( ) );

        Assert.Equal( epoch + 2, _sync.Epoch );
    }

    [Fact]
    public void AnInvalidExternalFileKeepsTheLibraryAndShowsOneNotice( )
    {
        _sync.Start( );
        var before = PaletteNames;
        File.WriteAllText( _store.WritePath, "{ not json" );

        _sync.Changed( _store.Load( ) );

        Assert.Equal( before, PaletteNames );
        Assert.Contains( "not applied", PresetsFailure( ) );
        Assert.Equal( "{ not json", File.ReadAllText( _store.WritePath ) );
    }

    [Fact]
    public void AStaleSaveDoesNotOverwriteReloadsTheFileAndNotifies( )
    {
        _sync.Start( );
        Assert.True( _settings.Save( WithPalette( "Settings" ) ).Success );

        var result = _sync.Save( WithPalette( "Overlay" ), _sync.Epoch );

        Assert.Equal( SettingsError.Conflict, result.Error );
        Assert.Contains( "Settings", _store.Load( ).Value!.Palettes.Select( palette => palette.Name ) );

        _sync.Conflicted( );

        Assert.Contains( "Settings", PaletteNames );
        Assert.Equal( "styles.json · Presets were changed in Settings; your last preset change was not saved.", PresetsFailure( ) );
    }

    [Fact]
    public void ASaveQueuedBeforeAnExternalChangeWasAppliedIsRefusedWithoutWriting( )
    {
        _sync.Start( );
        var queuedAt = _sync.Epoch;
        Assert.True( _settings.Save( WithPalette( "Settings" ) ).Success );
        _sync.Changed( _store.Load( ) );
        var written = File.ReadAllText( _store.WritePath );

        var result = _sync.Save( WithPalette( "Overlay" ), queuedAt );

        Assert.Equal( SettingsError.Conflict, result.Error );
        Assert.Equal( written, File.ReadAllText( _store.WritePath ) );
    }

    [Fact]
    public void ASuccessfulSaveUpdatesTheRememberedVersionSoTheNextSaveSucceeds( )
    {
        _sync.Start( );

        var first = _sync.Save( WithPalette( "One" ), _sync.Epoch );

        Assert.True( first.Success );
        Assert.Equal( first.Version, _sync.Version );
        Assert.True( _sync.Save( WithPalette( "Two" ), _sync.Epoch ).Success );
    }

    [Fact]
    public void AnUnreadableFileAtStartupStartsTheBuiltInsAndTheNextSaveReplacesIt( )
    {
        File.WriteAllText( _store.WritePath, "{ not json" );

        _sync.Start( );

        Assert.Contains( "could not be restored", PresetsFailure( ) );
        Assert.True( _sync.Save( WithPalette( "Mine" ), _sync.Epoch ).Success );
    }

    /// <summary>The current style condition and its existing Edit action.</summary>
    private string PresetsFailure( )
    {
        var nodes = _controller.Build( );
        Assert.Contains( nodes, node => node.Key.Owner == "recoveries:Presets" );

        return string.Join( " · ", nodes
            .Where( node => node.Key.Owner == "recoveries:label" )
            .Select( node => (( WidgetVisual ) node.Payload).Label ) );
    }
}
