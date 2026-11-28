using System.Security.Cryptography;
using System.Text.Json;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

public sealed record UiPreferenceDocument( int SchemaVersion, string BaseFingerprint, ToolbarConfig Toolbar, OverlayPreferences? Overlay = null );

public sealed record UiPreferenceResult( ToolbarConfig Toolbar, bool Restored = false, SettingsError? Error = null )
{
    public OverlayPreferences Overlay { get; init; } = new( );

    public bool NeedsSave { get; init; }
}

/// <summary>Owner-thread snapshots, with prepared writes executed by the application's ordered settings worker.</summary>
public sealed class UiPreferencesStore
{
    private AppConfig _config;

    private string _fingerprint = "";

    private readonly SettingsFile<UiPreferenceDocument> _file;

    private UiPreferenceDocument? _snapshot;

    private ToolbarConfig Authored => _config.Toolbar;

    public UiPreferencesStore( AppPaths paths, ToolbarConfig authored, FileOperations? files = null, AppConfig? overlayConfig = null )
    {
        _config = (overlayConfig ?? new( )) with { Toolbar = authored.Normalize( ) };
        UpdateFingerprint( );
        _file = new( paths.Ui, ConfigJson.Default.UiPreferenceDocument, Normalize, files ?? FileOperations.Durable,
            StorageLimits.UiPreferencesBytes, maximumSchemaVersion: LocalNames.SchemaVersion );
    }

    public UiPreferenceResult Load( )
    {
        var result = _file.Read( );
        var document = OfThisSchema( result.Value );
        _snapshot = document ?? new( LocalNames.SchemaVersion, _fingerprint, Authored );
        var restored = document is not null && IsToolbarCurrent( _snapshot );
        var overlay = (_snapshot.Overlay ?? new( )).Reconcile( _config );
        var changed = document?.Overlay is { } previous && !ReferenceEquals( overlay, previous );
        _snapshot = new( LocalNames.SchemaVersion, _fingerprint, restored ? _snapshot.Toolbar : Authored, overlay );
        var error = result.Error == SettingsError.NotFound ? null : result.Error;
        if ( !Authored.RememberState && overlay.Values.IsEmpty && error is null )
        {
            error = Delete( ).Error;
        }

        return new( _snapshot.Toolbar, restored, error ) { Overlay = overlay, NeedsSave = changed };
    }

    /// <summary>Reconcile the latest in-memory snapshot, including writes still queued, without reading or writing on the owner thread.</summary>
    public UiPreferenceResult Reconfigure( AppConfig config )
    {
        _config = config.Normalize( );
        UpdateFingerprint( );
        var snapshot = Snapshot;
        var restored = IsToolbarCurrent( snapshot );
        var overlay = (snapshot.Overlay ?? new( )).Reconcile( _config );
        _snapshot = new( LocalNames.SchemaVersion, _fingerprint, restored ? snapshot.Toolbar : Authored, overlay );

        return new( _snapshot.Toolbar, restored ) { Overlay = overlay, NeedsSave = snapshot != _snapshot };
    }

    public SettingsWriteResult Save( ToolbarConfig toolbar ) => PrepareSave( toolbar )( );

    public Func<SettingsWriteResult> PrepareSave( ToolbarConfig? toolbar = null, OverlayPreferences? overlay = null )
    {
        var snapshot = Snapshot;
        var remembered = (overlay ?? snapshot.Overlay ?? new( )).Reconcile( _config );
        var savedToolbar = Authored.RememberState ? (toolbar ?? snapshot.Toolbar).Normalize( ) : Authored;
        _snapshot = new( LocalNames.SchemaVersion, _fingerprint, savedToolbar, remembered );
        var write = _snapshot;
        var delete = !Authored.RememberState && remembered.Values.IsEmpty;

        return ( ) => delete ? Delete( ) : SaveOver( write );
    }

    /// <summary>
    /// Writes <paramref name="write"/> whole: the overlay owns its remembered choices. A file that changed since this store last read or
    /// wrote it, from outside or by a write whose publication was not confirmed, is taken as read and written over once, rather than
    /// refusing every later save until the app restarts.
    /// </summary>
    private SettingsWriteResult SaveOver( UiPreferenceDocument write )
    {
        var result = _file.Save( write );
        if ( result.Error != SettingsError.Conflict )
        {
            return result;
        }

        return _file.Save( write, _file.CaptureVersion( ) );
    }

    private SettingsWriteResult Delete( )
    {
        var result = _file.Delete( );
        if ( result.Success )
        {
            _file.Read( );
        }

        return result;
    }

    private UiPreferenceDocument Snapshot
    {
        get
        {
            if ( _snapshot is null )
            {
                Load( );
            }

            return _snapshot!;
        }
    }

    /// <summary>
    /// Only this schema is read. An earlier one came only from builds before Wayscriber 1.0, so its file counts as absent: the overlay
    /// starts from the authored settings and the next save replaces the file.
    /// </summary>
    private static UiPreferenceDocument? OfThisSchema( UiPreferenceDocument? document ) =>
        document is { SchemaVersion: LocalNames.SchemaVersion } ? document : null;

    private bool IsToolbarCurrent( UiPreferenceDocument document ) => Authored.RememberState && document.BaseFingerprint == _fingerprint;

    private static UiPreferenceDocument Normalize( UiPreferenceDocument document ) => document with { Toolbar = document.Toolbar.Normalize( ) };

    private void UpdateFingerprint( )
    {
        _fingerprint = Convert.ToHexStringLower( SHA256.HashData( JsonSerializer.SerializeToUtf8Bytes( Authored, ConfigJson.Default.ToolbarConfig ) ) );
    }
}

file static class LocalNames
{
    internal const int SchemaVersion = 2;
}
