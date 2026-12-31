using System.Collections.Immutable;
using Wayscriber.Config.Storage;

namespace Wayscriber.Config;

public sealed record ConfigIssue( string Path, SettingsError Error, string? Key = null );

public sealed record ConfigLoadResult( AppConfig Config, string WritePath, string? ReadPath, ImmutableArray<ConfigIssue> Issues )
{
    internal AppConfig? AuthoredConfig { get; init; }

    private static long _observations;

    // Process-local ordering for queued reads and publications, never part of the config format.
    internal long Observation { get; init; } = Observe( );

    internal static long Observe( ) => Interlocked.Increment( ref _observations );

    public bool HasFileError => Issues.Any( issue => issue.Key is null );

    public ConfigIssue? FileIssue => Issues.FirstOrDefault( issue => issue.Key is null );

    public string? FileError => Issues.FirstOrDefault( issue => issue.Key is null ) is { } issue
        ? System.IO.Path.GetFileName( issue.Path ) + ": " + issue.Error
        : null;

    public SettingsVersion? ReadVersion { get; init; }

    public SettingsVersion? Version { get; init; }
}

public sealed class ConfigurationStore
{
    private readonly SettingsFile<AppConfig> _selected;

    private readonly SettingsFile<AppConfig> _primary;

    public string WritePath => _selected.Path;

    /// <summary>Observes a queued save at its contested wait for deterministic concurrency tests.</summary>
    internal Action? WriterWaiting
    {
        set => _selected.WriterWaiting = value;
    }

    public ImmutableArray<string> WatchedPaths => WritePath == _primary.Path ? [WritePath] : [WritePath, _primary.Path];

    /// <param name="customPath">A configuration file chosen on a command line, which resolved it when it read it; it is not expanded again.</param>
    public ConfigurationStore( AppPaths paths, string? customPath = null, FileOperations? files = null )
    {
        files ??= FileOperations.Durable;
        _primary = new( paths.Config, ConfigJson.Default.AppConfig, config => config.Normalize( ), files, StorageLimits.ConfigBytes, ConfigReader.Read,
            ConfigReader.Write, maximumSchemaVersion: SettingNames.CurrentSchemaVersion, editConfig: ConfigDocumentEdit.Write, preserveMode: true );

        _selected = string.IsNullOrWhiteSpace( customPath )
            ? _primary
            : new( Path.GetFullPath( customPath ), ConfigJson.Default.AppConfig, config => config.Normalize( ), files, StorageLimits.ConfigBytes,
                ConfigReader.Read, ConfigReader.Write, maximumSchemaVersion: SettingNames.CurrentSchemaVersion, editConfig: ConfigDocumentEdit.Write,
                preserveMode: true );
    }

    /// <summary>Read and validate installed families on workers, without blocking the Settings UI.</summary>
    public Task<ConfigLoadResult> LoadAsync( ) => LoadAsync( waitForFonts: true );

    /// <summary>
    /// Reads the configuration on a worker, overlapping OS font enumeration when <paramref name="waitForFonts"/> is set. When false,
    /// validates immediately only if <see cref="SystemFontCatalog.Ready"/> is already populated.
    /// </summary>
    public async Task<ConfigLoadResult> LoadAsync( bool waitForFonts )
    {
        if ( !waitForFonts )
        {
            var loaded = await Task
                .Run( Load )
                .ConfigureAwait( false );

            var ready = SystemFontCatalog.Ready;

            return ready is null ? loaded : ready.Validate( loaded );
        }

        var fontsTask = SystemFontCatalog.LoadAsync( );
        var loadTask = Task.Run( Load );
        await Task
            .WhenAll( fontsTask, loadTask )
            .ConfigureAwait( false );

        return fontsTask.Result.Validate( loadTask.Result );
    }

    public ConfigLoadResult Load( )
    {
        var observation = ConfigLoadResult.Observe( );
        var issues = ImmutableArray.CreateBuilder<ConfigIssue>( );
        SettingsVersion? selectedVersion = null;
        foreach ( var file in WritePath == _primary.Path ? new[] { _selected } : [_selected, _primary] )
        {
            var result = file.Read( );
            if ( ReferenceEquals( file, _selected ) )
            {
                selectedVersion = result.Version;
            }

            if ( result.Value is not null )
            {
                issues.AddRange( result.Issues.Select( issue => new ConfigIssue( file.Path, issue.Error, issue.Key ) ) );

                return new( result.Value, WritePath, file.Path, issues.ToImmutable( ) )
                {
                    Observation = observation,
                    AuthoredConfig = result.AuthoredValue,
                    ReadVersion = result.Version,
                    Version = selectedVersion
                };
            }

            if ( result.Error != SettingsError.NotFound )
            {
                issues.Add( new( file.Path, result.Error!.Value ) );
            }
        }

        return new( new AppConfig( ), WritePath, null, issues.ToImmutable( ) ) { Observation = observation, Version = selectedVersion };
    }

    public SettingsWriteResult Save( AppConfig config, SettingsVersion? expected = null ) => _selected.Save( config, expected );

    /// <summary>The full indented effective configuration, independent of the authored file's layout.</summary>
    public static string Format( AppConfig config ) => System.Text.Encoding.UTF8.GetString( ConfigReader.Write( config ) );

    public SettingsWriteResult SaveSnapshot( ConfigLoadResult snapshot ) =>
        snapshot.Version is null ? new( SettingsError.Io ) : Save( snapshot.Config, snapshot.Version );
}
