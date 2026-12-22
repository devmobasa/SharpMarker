using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

public enum SettingsError
{
    NotFound, InvalidJson, UnsupportedSchema, InvalidValue, UnknownKey, KeyAlias, DuplicateKey, Conflict, Locked, Io, TooLarge,
    UnknownFont, FontCatalogUnavailable, SymbolicLink
}

public sealed record SettingsIssue( string Key, SettingsError Error );

public sealed record SettingsVersion( string Path, string Fingerprint )
{
    /// <summary>The hash of the bytes, which follows the file's identity in the fingerprint.</summary>
    private ReadOnlySpan<char> Content => Fingerprint.AsSpan( Fingerprint.LastIndexOf( ':' ) + 1 );

    /// <summary>Whether both versions name the same path with the same bytes, though it may be another file, as after a copy or a restart.</summary>
    internal bool HasContentOf( SettingsVersion other ) => Path == other.Path && Content.SequenceEqual( other.Content );
}

public sealed record SettingsReadResult<T>( T? Value, SettingsError? Error = null ) where T : class
{
    // The accepted source before normalization, for diagnostics whose locations depend on removed entries.
    internal T? AuthoredValue { get; init; }

    public System.Collections.Immutable.ImmutableArray<SettingsIssue> Issues { get; init; } = [];

    public SettingsVersion? Version { get; init; }
}

public sealed record SettingsWriteResult( SettingsError? Error = null )
{
    internal long Observation { get; init; }

    public bool Success => Error is null;

    public SettingsVersion? Version { get; init; }

    /// <summary>What a read of the written file reports, such as an entry that the save kept as it was.</summary>
    public System.Collections.Immutable.ImmutableArray<SettingsIssue> Issues { get; init; } = [];
}

/// <summary>Shared source-generated settings reader and durable writer for config and UI preferences.</summary>
/// <remarks>
/// A file larger than <paramref name="maximumBytes"/> is refused as <see cref="SettingsError.TooLarge"/>. It is never decoded,
/// replaced or deleted, so it stays in place for recovery. A save that would encode larger than the limit is refused the same
/// way before anything is published, so the previous file stays loadable. A symbolic link at the path is refused as
/// <see cref="SettingsError.SymbolicLink"/>; neither the link nor its target is read or changed.
/// </remarks>
public sealed class SettingsFile<T>(
    string path,
    JsonTypeInfo<T> typeInfo,
    Func<T, T> normalize,
    FileOperations files,
    long maximumBytes,
    Func<byte[], SettingsReadResult<T>>? decode = null,
    Func<T, byte[]>? encode = null,
    int maximumSchemaVersion = 1,
    Func<byte[], T, byte[]>? editConfig = null,
    bool preserveMode = false ) where T : class
{
    private const string TooLargeFingerprint = "too-large";

    private static readonly JsonDocumentOptions DocumentOptions = new( ) { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    internal string Path { get; } = System.IO.Path.GetFullPath( path );

    /// <summary>Test observation at FIFO contention, under the queue gate; callbacks must not block.</summary>
    internal Action? WriterWaiting { get; set; }

    private SettingsVersion? _version;

    /// <summary>The hash of the bytes this file last published or began to publish, whether or not the publication was confirmed.</summary>
    private string? _written;

    internal SettingsVersion Version => _version ??= CaptureVersion( );

    internal SettingsVersion CaptureVersion( )
    {
        var identity = Identity( );
        if ( !files.IsRegularFile( Path ) )
        {
            return new( Path, identity + ":" + Hash( [] ) );
        }

        // An oversized file is versioned by its identity alone; every write to it is refused.
        var fingerprint = ReadWithinLimit( ) is { } bytes ? Hash( bytes ) : TooLargeFingerprint;

        return new( Path, identity + ":" + fingerprint );
    }

    /// <summary>The file's bytes, or <see langword="null"/> when it is larger than this file's limit.</summary>
    private byte[]? ReadWithinLimit( )
    {
        try
        {
            return files.ReadRegular( Path, maximumBytes );
        }
        catch ( FileTooLargeException )
        {
            return null;
        }
    }

    private static string Hash( byte[] bytes ) => Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( bytes ) );

    /// <summary>
    /// The file's version when it holds exactly the bytes this file last published, as after a publication whose directory flush failed;
    /// none when it holds anything else, such as an edit from outside.
    /// </summary>
    internal SettingsVersion? OwnVersion( )
    {
        var version = CaptureVersion( );
        if ( !IsOwnWrite( version ) )
        {
            return null;
        }

        return version;
    }

    private bool IsOwnWrite( SettingsVersion version ) => _written is { } written && version.Fingerprint.EndsWith( written, StringComparison.Ordinal );

    public SettingsReadResult<T> Read( )
    {
        try
        {
            var status = files.Status( Path );
            if ( status is null )
            {
                _version = new( Path, LocalNames.MissingIdentity + ":" + Hash( [] ) );

                return new( null, SettingsError.NotFound ) { Version = _version };
            }

            if ( status.Value.IsSymbolicLink )
            {
                _version = new( Path, status.ToString( ) + ":" + Hash( [] ) );

                return new( null, SettingsError.SymbolicLink ) { Version = _version };
            }

            var bytes = ReadWithinLimit( );
            if ( bytes is null )
            {
                _version = new( Path, status.ToString( ) + ":" + TooLargeFingerprint );

                return new( null, SettingsError.TooLarge ) { Version = _version };
            }

            if ( files.Status( Path ) != status )
            {
                return new( null, SettingsError.Conflict );
            }

            var version = new SettingsVersion( Path, status.ToString( ) + ":" + Hash( bytes ) );
            _version = version;

            var schemaError = SchemaError( bytes );
            if ( schemaError is not null )
            {
                return new( null, schemaError ) { Version = version };
            }

            if ( decode is not null )
            {
                return decode( bytes ) with { Version = version };
            }

            var value = JsonSerializer.Deserialize( bytes, typeInfo );

            return value is null ? new( null, SettingsError.InvalidJson ) { Version = version } : new( normalize( value ) ) { Version = version };
        }
        catch ( Exception error ) when ( error is JsonException or ArgumentException or InvalidOperationException )
        {
            return new( null, SettingsError.InvalidJson ) { Version = _version };
        }
        catch ( StorageReadChangedException ) when ( OperatingSystem.IsWindows( ) )
        {
            return new( null, SettingsError.Conflict );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( null, OperatingSystem.IsWindows( ) && (error.HResult & 0xffff) is 32 or 33 ? SettingsError.Locked : SettingsError.Io );
        }
    }

    public SettingsWriteResult Save( T value, SettingsVersion? expected = null )
    {
        try
        {
            _ = Version;

            return SettingsWriters.Run( Path, ( ) => SaveOrdered( value, expected ?? Version ), WriterWaiting );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( SettingsError.Io );
        }
    }

    private SettingsWriteResult SaveOrdered( T value, SettingsVersion expected )
    {
        try
        {
            byte[]? encoded = null;
            if ( editConfig is null )
            {
                encoded = Encode( value, null );
                if ( encoded.Length > maximumBytes )
                {
                    return new( SettingsError.TooLarge );
                }
            }

            var directory = System.IO.Path.GetDirectoryName( Path )!;
            using var pinned = OperatingSystem.IsWindows( ) ? WindowsPrivateStorage.PinOrCreateSettingsDirectory( directory ) : null;
            if ( pinned is null )
            {
                Directory.CreateDirectory( directory );
            }

            using var lease = files.TryLock( Path + PathNames.Lock );
            if ( lease is null )
            {
                return new( SettingsError.Locked );
            }

            // One read under the lock gives the admission, the version and the edit's input; the file is checked again before it is replaced.
            var observed = Observe( );
            if ( observed.Refusal is { } refusal )
            {
                return new( refusal );
            }

            if ( observed.Version != expected )
            {
                return new( SettingsError.Conflict );
            }

            return WriteAdmitted( value, expected, encoded, observed.Bytes );
        }
        catch ( Exception error ) when ( error is JsonException or ArgumentException or InvalidOperationException )
        {
            return new( SettingsError.InvalidJson );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( SettingsError.Io );
        }
    }

    private SettingsWriteResult WriteAdmitted( T value, SettingsVersion expected, byte[]? encoded, byte[]? admitted )
    {
        var current = editConfig is not null ? admitted : null;
        var bytes = encoded ?? Encode( value, current );
        if ( bytes.Length > maximumBytes )
        {
            return new( SettingsError.TooLarge );
        }

        // The bytes used by the edit and backup must still be the revision admitted under this lock.
        if ( CaptureVersion( ) != expected )
        {
            return new( SettingsError.Conflict );
        }

        if ( editConfig is not null && current is not null )
        {
            if ( current.AsSpan( ).SequenceEqual( bytes ) )
            {
                _version = expected;

                return new( ) { Observation = ConfigLoadResult.Observe( ), Version = _version, Issues = IssuesIn( bytes ) };
            }

            ConfigBackups.Create( Path, current, files );
            if ( CaptureVersion( ) != expected )
            {
                return new( SettingsError.Conflict );
            }
        }

        _written = Hash( bytes );
        var create = OperatingSystem.IsWindows( ) && admitted is null && expected.Fingerprint.StartsWith(
            LocalNames.MissingIdentity + ":", StringComparison.Ordinal );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                files.PublishVerified( Path, bytes, !create, preserveMode, ( ) =>
                {
                    if ( CaptureVersion( ) != expected )
                    {
                        throw new SettingsPublicationConflict( );
                    }
                } );
            }
            else
            {
                files.Publish( Path, bytes, preserveMode: preserveMode );
            }
        }
        catch ( IOException error ) when ( error is SettingsPublicationConflict || create && (error.HResult & 0xffff) is 80 or 183 )
        {
            _written = null;

            return new( SettingsError.Conflict );
        }

        _version = PublishedVersion( bytes );

        // Stamp publication before releasing the profile lock; a later external read must be newer.
        return new( ) { Observation = ConfigLoadResult.Observe( ), Version = _version, Issues = IssuesIn( bytes ) };
    }

    private System.Collections.Immutable.ImmutableArray<SettingsIssue> IssuesIn( byte[] written ) => decode is null ? [] : decode( written ).Issues;

    private sealed class SettingsPublicationConflict : IOException;

    private byte[] Encode( T value, byte[]? current )
    {
        if ( editConfig is not null && current is not null )
        {
            return editConfig( current, value );
        }

        return encode is null ? JsonSerializer.SerializeToUtf8Bytes( normalize( value ), typeInfo ) : encode( value );
    }

    private SettingsError? AdmitWrite( ) => Observe( ).Refusal;

    /// <summary>
    /// The file as one read sees it: its version, what refuses a write over it, and its bytes when it is a regular file within the limit. A
    /// missing file may be written; a symbolic link, another kind of file, an oversized one and one of a future schema may not.
    /// </summary>
    private Observation Observe( )
    {
        var identity = Identity( );
        if ( !files.IsRegularFile( Path ) )
        {
            return new( new( Path, identity + ":" + Hash( [] ) ), IrregularRefusal( ), null );
        }

        if ( ReadWithinLimit( ) is not { } bytes )
        {
            return new( new( Path, identity + ":" + TooLargeFingerprint ), SettingsError.TooLarge, null );
        }

        return new( new( Path, identity + ":" + Hash( bytes ) ), FutureSchema( bytes ), bytes );
    }

    /// <summary>Why nothing is written over a path that names no regular file; none when it names nothing at all.</summary>
    private SettingsError? IrregularRefusal( )
    {
        if ( files.Status( Path ) is { IsSymbolicLink: true } )
        {
            return SettingsError.SymbolicLink;
        }

        return files.Exists( Path ) ? SettingsError.Io : null;
    }

    /// <summary>A Configurator save may repair malformed JSON, but must preserve a future schema.</summary>
    private SettingsError? FutureSchema( byte[] bytes )
    {
        try
        {
            return SchemaError( bytes ) == SettingsError.UnsupportedSchema ? SettingsError.UnsupportedSchema : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    /// <summary>The version of the bytes just published under the lock, from the file's new identity, without reading it back.</summary>
    private SettingsVersion PublishedVersion( byte[] bytes ) =>
        new( Path, Identity( ) + ":" + Hash( bytes ) );

    /// <summary>Which file the path names now, by its status, or that none does.</summary>
    private string Identity( ) => files.Status( Path )?.ToString( ) ?? LocalNames.MissingIdentity;

    private sealed record Observation( SettingsVersion Version, SettingsError? Refusal, byte[]? Bytes );

    /// <summary>Removes the file under its lock, unless it is one a save would refuse to replace; a missing file counts as removed.</summary>
    public SettingsWriteResult Delete( )
    {
        try
        {
            if ( !files.Exists( Path ) )
            {
                return new( );
            }

            using var lease = files.TryLock( Path + PathNames.Lock );
            if ( lease is null )
            {
                return new( SettingsError.Locked );
            }

            var admission = AdmitWrite( );
            if ( admission is not null )
            {
                return new( admission );
            }

            files.Delete( Path );
            files.FlushDirectory( System.IO.Path.GetDirectoryName( Path )! );

            return new( );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( SettingsError.Io );
        }
    }

    private SettingsError? SchemaError( byte[] bytes )
    {
        using var document = JsonDocument.Parse( bytes, DocumentOptions );
        if ( document.RootElement.ValueKind != JsonValueKind.Object )
        {
            return SettingsError.InvalidJson;
        }

        foreach ( var property in document.RootElement.EnumerateObject( ) )
        {
            if ( !property.Name.Equals( "schemaVersion", StringComparison.OrdinalIgnoreCase ) )
            {
                continue;
            }

            if ( property.Value.ValueKind != JsonValueKind.Number ||
                 !property
                     .Value.GetRawText( )
                     .All( char.IsAsciiDigit ) )
            {
                return SettingsError.InvalidJson;
            }

            if ( !property.Value.TryGetInt64( out var version ) || version > maximumSchemaVersion )
            {
                return SettingsError.UnsupportedSchema;
            }

            if ( version < 1 )
            {
                return SettingsError.InvalidJson;
            }
        }

        return null;
    }
}

file static class LocalNames
{
    /// <summary>The identity of a path that names no file; a read that finds none and a save that observes none version it alike.</summary>
    internal const string MissingIdentity = "missing";
}
