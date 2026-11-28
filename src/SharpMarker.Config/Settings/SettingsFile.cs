using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

public enum SettingsError
{
    NotFound, InvalidJson, UnsupportedSchema, InvalidValue, UnknownKey, KeyAlias, DuplicateKey, Conflict, Locked, Io, TooLarge,
    UnknownFont, FontCatalogUnavailable
}

public sealed record SettingsIssue( string Key, SettingsError Error );

public sealed record SettingsVersion( string Path, string Fingerprint );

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
}

/// <summary>Shared source-generated settings reader and durable writer for config and UI preferences.</summary>
/// <remarks>
/// A file larger than <paramref name="maximumBytes"/> is refused as <see cref="SettingsError.TooLarge"/>. It is never decoded,
/// replaced or deleted, so it stays in place for recovery. A save that would encode larger than the limit is refused the same
/// way before anything is published, so the previous file stays loadable.
/// </remarks>
public sealed class SettingsFile<T>(
    string path,
    JsonTypeInfo<T> typeInfo,
    Func<T, T> normalize,
    FileOperations files,
    long maximumBytes,
    Func<byte[], SettingsReadResult<T>>? decode = null,
    Func<T, byte[]>? encode = null,
    bool followLinks = false,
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

    private string Target => followLinks ? files.ResolvePath( Path ) : Path;

    internal SettingsVersion CaptureVersion( )
    {
        var target = Target;
        var identity = Identity( target );
        if ( !files.IsRegularFile( target ) )
        {
            return new( target, identity + ":" + Hash( [] ) );
        }

        // An oversized file is versioned by its identity alone; every write to it is refused.
        var fingerprint = ReadWithinLimit( target ) is { } bytes ? Hash( bytes ) : TooLargeFingerprint;

        return new( target, identity + ":" + fingerprint );
    }

    /// <summary>The file's bytes, or <see langword="null"/> when it is larger than this file's limit.</summary>
    private byte[]? ReadWithinLimit( string target )
    {
        try
        {
            return files.ReadRegular( target, maximumBytes );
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
            var target = Target;
            var status = files.Status( target );
            if ( status is null )
            {
                _version = new( target, LocalNames.MissingIdentity + ":" + Hash( [] ) );

                return new( null, SettingsError.NotFound ) { Version = _version };
            }

            var bytes = ReadWithinLimit( target );
            if ( bytes is null )
            {
                _version = new( target, status.ToString( ) + ":" + TooLargeFingerprint );

                return new( null, SettingsError.TooLarge ) { Version = _version };
            }

            if ( files.Status( target ) != status || Target != target )
            {
                return new( null, SettingsError.Conflict );
            }

            var version = new SettingsVersion( target, status.ToString( ) + ":" + Hash( bytes ) );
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
            var target = Target;

            return SettingsWriters.Run( target, ( ) => SaveOrdered( value, expected ?? Version, target ), WriterWaiting );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( SettingsError.Io );
        }
    }

    private SettingsWriteResult SaveOrdered( T value, SettingsVersion expected, string target )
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

            var directory = System.IO.Path.GetDirectoryName( target )!;
            using var pinned = OperatingSystem.IsWindows( ) ? WindowsPrivateStorage.PinOrCreateSettingsDirectory( directory ) : null;
            if ( pinned is null )
            {
                Directory.CreateDirectory( directory );
            }

            using var lease = files.TryLock( target + PathNames.Lock );
            if ( lease is null )
            {
                return new( SettingsError.Locked );
            }

            // One read under the lock gives the admission, the version and the edit's input; the file is checked again before it is replaced.
            var observed = Observe( target );
            if ( observed.Refusal is { } refusal )
            {
                return new( refusal );
            }

            if ( observed.Version != expected )
            {
                return new( SettingsError.Conflict );
            }

            return WriteAdmitted( value, expected, target, encoded, observed.Bytes );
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

    private SettingsWriteResult WriteAdmitted( T value, SettingsVersion expected, string target, byte[]? encoded, byte[]? admitted )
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

                return new( ) { Observation = ConfigLoadResult.Observe( ), Version = _version };
            }

            ConfigBackups.Create( Path, target, current, files );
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
                files.PublishVerified( target, bytes, !create, preserveMode || followLinks, ( ) =>
                {
                    if ( CaptureVersion( ) != expected )
                    {
                        throw new SettingsPublicationConflict( );
                    }
                } );
            }
            else
            {
                files.Publish( target, bytes, preserveMode: preserveMode || followLinks );
            }
        }
        catch ( IOException error ) when ( error is SettingsPublicationConflict || create && (error.HResult & 0xffff) is 80 or 183 )
        {
            _written = null;

            return new( SettingsError.Conflict );
        }

        _version = PublishedVersion( target, bytes );

        // Stamp publication before releasing the profile lock; a later external read must be newer.
        return new( ) { Observation = ConfigLoadResult.Observe( ), Version = _version };
    }

    private sealed class SettingsPublicationConflict : IOException;

    private byte[] Encode( T value, byte[]? current )
    {
        if ( editConfig is not null && current is not null )
        {
            return editConfig( current, value );
        }

        return encode is null ? JsonSerializer.SerializeToUtf8Bytes( normalize( value ), typeInfo ) : encode( value );
    }

    private SettingsError? AdmitWrite( ) => Observe( Target ).Refusal;

    /// <summary>
    /// The file as one read sees it: its version, what refuses a write over it, and its bytes when it is a regular file within the limit. A
    /// missing file may be written; another kind of file, an oversized one and one of a future schema may not.
    /// </summary>
    private Observation Observe( string target )
    {
        var identity = Identity( target );
        if ( !files.IsRegularFile( target ) )
        {
            var refusal = files.Exists( target ) ? SettingsError.Io : ( SettingsError? ) null;

            return new( new( target, identity + ":" + Hash( [] ) ), refusal, null );
        }

        if ( ReadWithinLimit( target ) is not { } bytes )
        {
            return new( new( target, identity + ":" + TooLargeFingerprint ), SettingsError.TooLarge, null );
        }

        return new( new( target, identity + ":" + Hash( bytes ) ), FutureSchema( bytes ), bytes );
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
    private SettingsVersion PublishedVersion( string target, byte[] bytes ) =>
        new( target, Identity( target ) + ":" + Hash( bytes ) );

    /// <summary>Which file the path names now, by its status, or that none does.</summary>
    private string Identity( string target ) => files.Status( target )?.ToString( ) ?? LocalNames.MissingIdentity;

    private sealed record Observation( SettingsVersion Version, SettingsError? Refusal, byte[]? Bytes );

    internal SettingsWriteResult Delete( )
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
