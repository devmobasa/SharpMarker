using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview;

/// <summary>Authored settings and remembered choices restored from the isolated Mac profile.</summary>
internal sealed record PreviewPreferences( AppConfig Authored, ToolbarConfig Toolbar, OverlayPreferences Overlay, StyleLibrary Styles )
{
    internal OnboardingDocument? Onboarding { get; init; }

    internal string? ReleaseNotice { get; init; }

    internal PaletteRecents PaletteRecents { get; init; } = PaletteRecents.Empty;

    internal ImmutableArray<string> Problems { get; init; } = [];

    internal bool DefaultSessionConfigReadable { get; init; } = true;

    internal static PreviewPreferences Defaults { get; } = new( PreviewProfile.DefaultConfig, PreviewProfile.DefaultConfig.Toolbar, new( ),
        StyleLibrary.BuiltIns );
}

/// <summary>
/// Shared conflict-aware stores rooted entirely in the Mac profile. The owner prepares immutable snapshots; the settings queue alone
/// reads and writes the stores on its ordered worker. Damaged content is copied aside before a later repair may replace it.
/// </summary>
internal sealed class PreviewProfile
{
    private readonly AppPaths _paths;

    private readonly ConfigurationStore _config;

    private readonly StyleLibraryStore _styles;

    private UiPreferencesStore _ui;

    private readonly OnboardingStore _onboarding;

    private readonly PaletteRecentsStore _paletteRecents;

    private ToolbarConfig _toolbar = DefaultConfig.Toolbar;

    private OverlayPreferences _overlay = new( );

    private ImmutableHashSet<string> _kept = [];

    private long _generation;

    internal PreviewProfile( string directory, bool keepPaletteRecents = false )
    {
        _paths = AppPaths.ForProfile( directory );
        _config = new( _paths );
        _styles = new( _paths.Styles );
        _onboarding = new( _paths.Onboarding );
        _paletteRecents = new( _paths );
        _ui = new( _paths, DefaultConfig.Toolbar, overlayConfig: DefaultConfig );

        if ( keepPaletteRecents )
        {
            _kept = _kept.Add( _paths.PaletteRecents );
        }
    }

    internal static AppConfig DefaultConfig { get; } = new( ) { Toolbar = new( ) { PositionY = InitialToolbarY } };

    internal string ConfigPath => _paths.Config;

    internal string UiPath => _paths.Ui;

    internal string StylesPath => _paths.Styles;

    internal bool KeepsPaletteRecents => _kept.Contains( _paths.PaletteRecents );

    internal PreviewPreferences Load( )
    {
        Interlocked.Increment( ref _generation );

        // Check before any store creates state, as on Linux. Recovery copies also establish an existing profile.
        var existing = HasExistingProfile( );
        var problems = ImmutableArray.CreateBuilder<string>( );
        var config = _config.Load( );
        RequireReadable( config.FileIssue?.Error );
        PreserveProblem( ConfigPath, config.FileIssue?.Error, problems );
        var authored = config.ReadPath is null ? DefaultConfig : config.Config;
        _ui = new( _paths, authored.Toolbar, overlayConfig: authored );
        var ui = _ui.Load( );
        RequireReadable( ui.Error );
        PreserveProblem( UiPath, ui.Error, problems );

        var toolbar = ui.Toolbar;
        var remembered = authored.Toolbar.RememberState && toolbar.RememberState && ui.Restored;
        _toolbar = remembered ? toolbar : authored.Toolbar with { RememberState = toolbar.RememberState };

        _overlay = ui.Overlay;
        var styles = _styles.Load( );
        RequireReadable( styles.Error );
        PreserveProblem( StylesPath, styles.Error, problems );

        var onboarding = LoadOnboarding( existing, problems );
        var recents = LoadPaletteRecents( problems );

        return new( authored, _toolbar, _overlay, styles.Value! )
        {
            Onboarding = onboarding,
            ReleaseNotice = WhatsNewStore.PendingNotice( _paths, PreviewBuild.Version, onboarding.LastNotifiedRelease ),
            PaletteRecents = recents,
            Problems = problems.ToImmutable( ),
            DefaultSessionConfigReadable = !config.HasFileError &&
                !config.Issues.Any( issue => issue is { Key: "session", Error: SettingsError.InvalidValue } or
                { Key: "session.path", Error: SettingsError.InvalidValue or SettingsError.DuplicateKey } )
        };
    }

    internal void SeedReleaseMarker( ) => WhatsNewStore.Seed( _paths, PreviewBuild.Version );

    private bool HasExistingProfile( ) =>
        File.Exists( _paths.DefaultSession ) || File.Exists( UiPath ) || File.Exists( StylesPath ) || File.Exists( _paths.Catalogue ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, PreviewRecoveryStore.PrimaryFile ) ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, PreviewRecoveryStore.BackupFile ) );

    internal Action PrepareOnboarding( OnboardingDocument document )
    {
        var snapshot = document.Normalize( );
        var generation = Volatile.Read( ref _generation );

        return ( ) =>
        {
            RequireGeneration( generation );
            RequireWritable( _paths.Onboarding );
            RequireSuccess( _paths.Onboarding, _onboarding.Save( snapshot ) );
        };
    }

    internal Action PreparePaletteRecents( PaletteRecents recents )
    {
        var generation = Volatile.Read( ref _generation );

        return ( ) =>
        {
            RequireGeneration( generation );
            RequireWritable( _paths.PaletteRecents );
            RequireSuccess( _paths.PaletteRecents, _paletteRecents.Save( recents ) );
        };
    }

    private PaletteRecents LoadPaletteRecents( ImmutableArray<string>.Builder problems )
    {
        if ( KeepsPaletteRecents )
        {
            return PaletteRecents.Empty;
        }

        var recents = _paletteRecents.Read( );
        if ( OperatingSystem.IsWindows( ) && recents.Error == SettingsError.Io )
        {
            PreserveProblem( _paths.PaletteRecents, recents.Error, problems );
        }
        else
        {
            RequireReadable( recents.Error );
        }

        return recents.Value ?? PaletteRecents.Empty;
    }

    private OnboardingDocument LoadOnboarding( bool existing, ImmutableArray<string>.Builder problems )
    {
        var file = new SettingsFile<OnboardingDocument>( _paths.Onboarding, OnboardingJson.Default.OnboardingDocument, document => document.Normalize( ),
            FileOperations.Durable, StorageLimits.OnboardingBytes );
        var read = file.Read( );
        RequireReadable( read.Error );
        if ( read.Error is not (null or SettingsError.NotFound) )
        {
            _kept = _kept.Add( _paths.Onboarding );
            problems.Add( $"onboarding.json could not be used and is kept unchanged; the tour stays off. {read.Error}" );
        }

        return _onboarding.Load( existing );
    }

    internal Action PrepareToolbar( ToolbarConfig toolbar )
    {
        _toolbar = toolbar.Normalize( );

        return PrepareUi( );
    }

    internal Action PrepareOverlay( OverlayPreferences overlay )
    {
        _overlay = overlay;

        return PrepareUi( );
    }

    internal Action PrepareConfig( AppConfig authored )
    {
        var snapshot = authored.Normalize( );
        var generation = Volatile.Read( ref _generation );

        return ( ) =>
        {
            RequireGeneration( generation );
            RequireWritable( ConfigPath );
            RequireSuccess( ConfigPath, _config.Save( snapshot ) );
            _ui.Reconfigure( snapshot );
        };
    }

    internal Action PrepareStyles( StyleLibrary library )
    {
        if ( StyleLibraryStore.Problem( library ) is { } problem )
        {
            throw new InvalidDataException( "The style library cannot be saved: " + problem.Kind );
        }

        var generation = Volatile.Read( ref _generation );

        return ( ) =>
        {
            RequireGeneration( generation );
            RequireWritable( StylesPath );
            RequireSuccess( StylesPath, _styles.Save( library ) );
        };
    }

    private Action PrepareUi( )
    {
        var toolbar = _toolbar;
        var overlay = _overlay;
        var generation = Volatile.Read( ref _generation );

        return ( ) =>
        {
            RequireGeneration( generation );
            RequireWritable( UiPath );
            RequireSuccess( UiPath, _ui.PrepareSave( toolbar, overlay )( ) );
        };
    }

    private void RequireGeneration( long generation )
    {
        if ( generation != Volatile.Read( ref _generation ) )
        {
            throw new IOException( "Settings changed during reload; retry the edit against the reloaded profile." );
        }
    }

    private void RequireWritable( string path )
    {
        if ( _kept.Contains( path ) )
        {
            throw new IOException( $"{Path.GetFileName( path )} is kept unchanged; fix or remove it to save again." );
        }
    }

    private static void RequireSuccess( string path, SettingsWriteResult result )
    {
        if ( !result.Success )
        {
            throw new IOException( $"{Path.GetFileName( path )} could not be saved: {result.Error}." );
        }
    }

    private void PreserveProblem( string path, SettingsError? error, ImmutableArray<string>.Builder problems )
    {
        if ( error is null or SettingsError.NotFound )
        {
            return;
        }

        var name = Path.GetFileName( path );
        if ( OperatingSystem.IsWindows( ) )
        {
            if ( error != SettingsError.InvalidJson || !TryPreserveWindowsDamage( path ) )
            {
                _kept = _kept.Add( path );
            }

            problems.Add( $"{name} could not be used and its original bytes were kept. {error}" );
        }
        else if ( TryPreserveDamaged( path ) )
        {
            problems.Add( $"{name} could not be used, so its defaults apply; a copy is kept as {name}{DamagedSuffix}. {error}" );
        }
        else
        {
            _kept = _kept.Add( path );
            problems.Add( $"{name} could not be used and is kept unchanged; its defaults apply until it is fixed. {error}" );
        }
    }

    private static void RequireReadable( SettingsError? error )
    {
        if ( OperatingSystem.IsWindows( ) && error is SettingsError.Locked or SettingsError.Conflict )
        {
            throw new WindowsProfileBusyException( );
        }

        if ( OperatingSystem.IsWindows( ) && error == SettingsError.Io )
        {
            throw new IOException( "The Windows profile could not be read consistently. " + error );
        }
    }

    private bool TryPreserveWindowsDamage( string path )
    {
        try
        {
            var limit = path == StylesPath ? StorageLimits.StyleLibraryBytes : StorageLimits.ConfigBytes;
            var bytes = NativeFiles.ReadRegular( path, limit );
            var hash = Convert.ToHexString( SHA256.HashData( bytes ) );
            var prefix = path + ".damaged-windows-";
            var copy = prefix + hash;
            if ( NativeFiles.Exists( copy ) )
            {
                return NativeFiles.ReadRegular( copy, limit ).AsSpan( ).SequenceEqual( bytes );
            }

            if ( Directory.EnumerateFileSystemEntries( Path.GetDirectoryName( path )!, Path.GetFileName( prefix ) + "*" )
                 .Take( WindowsDamagedCopyLimit ).Count( ) == WindowsDamagedCopyLimit )
            {
                return false;
            }

            FileOperations.Durable.Publish( copy, bytes, replace: false );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( error.Message );

            return false;
        }
    }

    private const int WindowsDamagedCopyLimit = 3;

    private static bool TryPreserveDamaged( string path )
    {
        try
        {
            File.Copy( path, path + DamagedSuffix, overwrite: true );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( error );

            return false;
        }
    }

    private const string DamagedSuffix = ".damaged";

    /// <summary>Where a profile without remembered toolbar choices starts the toolbar, as a fraction of the display's height.</summary>
    private const float InitialToolbarY = 0.12f;
}

internal sealed class WindowsProfileBusyException( ) : IOException( "A Windows settings file is changing or held by another process." );
