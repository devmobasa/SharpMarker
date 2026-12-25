using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;
using SharpMarker.Services.Updates;

namespace SharpMarker.Desktop;

/// <summary>Authored settings and remembered choices restored from the isolated Mac profile.</summary>
internal sealed record PreviewPreferences( AppConfig Authored, ToolbarConfig Toolbar, OverlayPreferences Overlay, StyleLibrary Styles )
{
    internal OnboardingDocument? Onboarding { get; init; }

    internal string? ReleaseNotice { get; init; }

    internal PaletteRecents PaletteRecents { get; init; } = PaletteRecents.Empty;

    internal ImmutableArray<PreviewNotice> Problems { get; init; } = [];

    internal bool DefaultSessionConfigReadable { get; init; } = true;

    /// <summary>Whether the file's update settings could not be read, which holds back every release check.</summary>
    internal bool UpdateSettingsInvalid { get; init; }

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

    private readonly PreviewFailures _failures;

    internal PreviewProfile( string directory, bool keepPaletteRecents = false, PreviewFailures? failures = null )
    {
        _failures = failures ?? new( );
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
        var problems = ImmutableArray.CreateBuilder<PreviewNotice>( );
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
            UpdateSettingsInvalid = ReleaseUpdateCheck.HasInvalidConfiguration( config ),
            DefaultSessionConfigReadable = !config.HasFileError &&
                !config.Issues.Any( issue => issue is { Key: "session", Error: SettingsError.InvalidValue } or
                { Key: "session.path", Error: SettingsError.InvalidValue or SettingsError.DuplicateKey } )
        };
    }

    internal void SeedReleaseMarker( ) => WhatsNewStore.Seed( _paths, PreviewBuild.Version );

    private bool HasExistingProfile( ) =>
        File.Exists( _paths.DefaultSession ) || File.Exists( UiPath ) || File.Exists( StylesPath ) || File.Exists( _paths.Catalogue ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, LegacyCheckpointImporter.PrimaryFile ) ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, LegacyCheckpointImporter.BackupFile ) ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) ||
        File.Exists( Path.Combine( _paths.StateDirectory, LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) );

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

    private PaletteRecents LoadPaletteRecents( ImmutableArray<PreviewNotice>.Builder problems )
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

    private OnboardingDocument LoadOnboarding( bool existing, ImmutableArray<PreviewNotice>.Builder problems )
    {
        var file = new SettingsFile<OnboardingDocument>( _paths.Onboarding, OnboardingJson.Default.OnboardingDocument, document => document.Normalize( ),
            FileOperations.Durable, StorageLimits.OnboardingBytes );
        var read = file.Read( );
        RequireReadable( read.Error );
        if ( read.Error is not (null or SettingsError.NotFound) )
        {
            _kept = _kept.Add( _paths.Onboarding );
            problems.Add( text => text.HostProfile.TourStaysOff( Path.GetFileName( _paths.Onboarding ), text.Configuration.Error( read.Error ) ) );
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
            throw new PreviewNoticeException( text => text.HostProfile.StylesNotSaved( problem.Kind.ToString( ) ) );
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
            throw new PreviewNoticeException( static text => text.HostProfile.ReloadedMeanwhile );
        }
    }

    private void RequireWritable( string path )
    {
        if ( _kept.Contains( path ) )
        {
            throw new PreviewNoticeException( text => text.HostProfile.FileKept( Path.GetFileName( path ) ) );
        }
    }

    private static void RequireSuccess( string path, SettingsWriteResult result )
    {
        if ( !result.Success )
        {
            throw new PreviewNoticeException( text => text.HostProfile.FileNotSaved( Path.GetFileName( path ), text.Configuration.Error( result.Error ) ) );
        }
    }

    private void PreserveProblem( string path, SettingsError? error, ImmutableArray<PreviewNotice>.Builder problems )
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

            problems.Add( text => text.HostProfile.OriginalKept( name, text.Configuration.Error( error ) ) );
        }
        else if ( TryPreserveDamaged( path ) )
        {
            problems.Add( text => text.HostProfile.DefaultsWithCopy( name, name + DamagedSuffix, text.Configuration.Error( error ) ) );
        }
        else
        {
            _kept = _kept.Add( path );
            problems.Add( text => text.HostProfile.DefaultsUntilFixed( name, text.Configuration.Error( error ) ) );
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
            throw new PreviewNoticeException( text => text.HostProfile.Unreadable( text.Configuration.Error( error ) ) );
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
            _failures.Report( PreviewFailureNames.DamagedSettingsCopy, error );

            return false;
        }
    }

    private const int WindowsDamagedCopyLimit = 3;

    private bool TryPreserveDamaged( string path )
    {
        try
        {
            File.Copy( path, path + DamagedSuffix, overwrite: true );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            _failures.Report( PreviewFailureNames.DamagedSettingsCopy, error );

            return false;
        }
    }

    private const string DamagedSuffix = ".damaged";

    /// <summary>Where a profile without remembered toolbar choices starts the toolbar, as a fraction of the display's height.</summary>
    private const float InitialToolbarY = 0.12f;
}

internal sealed class WindowsProfileBusyException( ) : PreviewNoticeException( static text => text.HostProfile.Busy );
