using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Wire;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

public enum LoadError
{
    InvalidJson, WrongKind, UnsupportedSchema, UnsafeAssetsDirectory, InvalidGeometry, InvalidDocument, MissingAsset, AssetLimit, Locked, Io, NotFound, TooLarge
}

public sealed record StoredSession( Session Session, long Revision, string AssetsDir, DateTimeOffset SavedAtUtc ) : IDisposable
{
    private ImmutableDictionary<AssetId, RetainedAsset> _retained = ImmutableDictionary<AssetId, RetainedAsset>.Empty;

    /// <summary>The bytes of the images in the session's folder, as last counted when it was loaded or saved.</summary>
    public long AssetBytes { get; internal set; }

    public ImmutableHashSet<AssetId> MissingAssets { get; init; } = [];

    /// <summary>The opened page holds more shapes than editing may add to it; none for a page within the limit.</summary>
    public ShapesOverLimit? ShapesOverLimit { get; init; }

    /// <summary>Set when a load opened the backup in place of the root; a save writes the root again, so the saved session has none.</summary>
    public OpenedBackup? OpenedBackup { get; init; }

    /// <summary>The undo steps a load could not restore.</summary>
    public ImmutableArray<HistoryWarning> LostUndo { get; init; } = [];

    /// <summary>
    /// Set when the image folder that the file names is not this file's own, as after the file was renamed or copied by hand. The next save
    /// gives the session this id and an image folder of its own, so two files never share either. Every retry of that save uses the same one.
    /// </summary>
    internal Guid? ReplacementId { get; init; }

    /// <summary>Whether the session was read without an image folder of its own.</summary>
    internal bool Detached => ReplacementId is not null;

    public ImmutableDictionary<AssetId, RetainedAsset> RetainedAssets
    {
        get => _retained;
        init
        {
            var owned = ImmutableDictionary.CreateBuilder<AssetId, RetainedAsset>( );
            try
            {
                foreach ( var pair in value )
                {
                    owned.Add( pair.Key, pair.Value.Retain( ) );
                }
            }
            catch
            {
                foreach ( var asset in owned.Values )
                {
                    asset.Dispose( );
                }

                throw;
            }

            Dispose( );
            _retained = owned.ToImmutable( );
        }
    }

    private StoredSession( StoredSession other )
    {
        _retained = ImmutableDictionary<AssetId, RetainedAsset>.Empty;
        Session = other.Session;
        Revision = other.Revision;
        AssetsDir = other.AssetsDir;
        SavedAtUtc = other.SavedAtUtc;
        MissingAssets = other.MissingAssets;
        ShapesOverLimit = other.ShapesOverLimit;
        OpenedBackup = other.OpenedBackup;
        LostUndo = other.LostUndo;
        ReplacementId = other.ReplacementId;
        AssetBytes = other.AssetBytes;
        RetainedAssets = other.RetainedAssets;
    }

    public StoredSession Retain( ) => this with { };

    public void Dispose( )
    {
        var retired = Interlocked.Exchange( ref _retained, ImmutableDictionary<AssetId, RetainedAsset>.Empty );
        foreach ( var asset in retired.Values )
        {
            asset.Dispose( );
        }
    }
}

/// <summary>
/// Why a load opened the backup, which is one save older than the root: the root's error, <see cref="LoadError.NotFound"/> when the root
/// was missing, and the damaged copy that keeps an unreadable root's bytes, if one was made.
/// </summary>
public sealed record OpenedBackup( LoadError RootError, string? DamagedCopy );

public sealed record LoadResult( StoredSession? Value, LoadError? Error = null )
{
    /// <summary>The storage failure behind the error, with its exception and native code; never part of a stored session.</summary>
    public StorageFailure? Failure { get; init; }

    public int? SchemaVersion { get; init; }

    public bool Success => Value is not null && Error is null;

    public ImmutableArray<AssetId> MissingImages { get; init; } = [];

    public bool RecoveredFromBackup { get; init; }

    public ImmutableArray<HistoryWarning> HistoryWarnings { get; init; } = [];
}

/// <summary>
/// Sessions as files. Sessions are written in schema 2, boards with their pages. Each published schema keeps its own wire types and
/// decoding, so a newer schema never changes how an older file reads.
/// </summary>
public static partial class SessionCodec
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    public static bool SafeAssetsDirectory( string name ) => name.EndsWith( ConfigTokens.StorageNames.Assets, StringComparison.Ordinal ) &&
                                                             name.Length > 7 &&
                                                             !name.Contains( '/' ) &&
                                                             !name.Contains( '\\' ) &&
                                                             name != StorageNames.ParentDirectory &&
                                                             name.IndexOfAny( ['\0', ':'] ) < 0;

    /// <summary>Whether this build reads sessions saved in <paramref name="schema"/>: each published one, and none newer.</summary>
    internal static bool Reads( int schema ) => schema is 2 or AnchoredSchema;

    /// <summary>Schema 2 with the canvas anchor and the pages views keep, for a session shown across several monitors.</summary>
    internal const int AnchoredSchema = 3;

    public static byte[] Encode( Session session, long revision, string assetsDir, DateTimeOffset savedAtUtc, int maximumHistorySteps = HistoryCodec.MaxSteps )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( maximumHistorySteps );
        ArgumentOutOfRangeException.ThrowIfGreaterThan( maximumHistorySteps, DrawingDefaultLimits.MaximumUndoLimit );

        if ( revision < 0 ||
             !SafeAssetsDirectory( assetsDir ) ||
             !DocumentValidator.ValidateSession( session, Kinds )
                 .IsEmpty )
        {
            throw new ArgumentException( "Invalid session publication." );
        }

        var pool = new Dictionary<string, GeometryDto>( StringComparer.Ordinal );
        var geometryKeys = new Dictionary<GeometryDto, string>( );

        ShapeDto Pack( Shape shape )
        {
            var geometry = ShapeWire.Geometry( shape );
            if ( geometryKeys.TryGetValue( geometry, out var key ) )
            {
                return ShapeWire.Pack( shape, key );
            }

            var bytes = WireHash.GeometryBytes( geometry );
            var hash = WireHash.Of( bytes );
            geometryKeys.Add( geometry, hash );
            if ( pool.TryGetValue( hash, out var existing ) &&
                 !WireHash.GeometryBytes( existing )
                     .AsSpan( )
                     .SequenceEqual( bytes ) )
            {
                throw new GeometryException( );
            }

            pool.TryAdd( hash, geometry );

            return ShapeWire.Pack( shape, hash );
        }

        var document = Document( session.Document, Pack );
        var currentGeometry = pool.Keys.ToHashSet( StringComparer.Ordinal );
        var history = HistoryCodec.Capture( session, Pack, pool, maximumHistorySteps );
        foreach ( var version in history.ShapePool.Values )
        {
            currentGeometry.Add( JsonSerializer.Deserialize( version, SessionJson.Default.ShapeDto )!.Geometry );
        }

        var geometry = pool
            .Where( pair => currentGeometry.Contains( pair.Key ) )
            .ToDictionary( pair => pair.Key, pair => JsonSerializer.SerializeToElement( pair.Value, SessionJson.Default.GeometryDto ) );

        var offsets = session.PageOffsets.ToDictionary( pair => pair.Key.Value, pair => new PointDto( pair.Value.X, pair.Value.Y ) );
        var anchor = session.CanvasAnchor is { } point ? new PointDto( point.X, point.Y ) : null;
        var views = session.ViewPages.IsEmpty ? null : session.ViewPages.ToDictionary( pair => pair.Key, pair => pair.Value.Value, StringComparer.Ordinal );
        var schema = anchor is null && views is null ? 2 : AnchoredSchema;
        var info = new InfoDto( session.Info.Id, session.Info.Name, session.Info.CreatedUtc );
        var dto = new SessionV2Dto( StorageNames.WayscriberSession, schema, revision, savedAtUtc, info, assetsDir, geometry, document,
            JsonSerializer.SerializeToElement( history, SessionJson.Default.HistoryDto ), Tools( session.Tools ), session
                .RecentColors.Select( color => color.ToHex( ) )
                .ToArray( ), offsets, anchor, views );

        return JsonSerializer.SerializeToUtf8Bytes( dto, SessionJson.Default.SessionV2Dto );
    }

    public static LoadResult Decode( ReadOnlySpan<byte> bytes )
    {
        try
        {
            var header = Header( bytes, out var schema );
            if ( header is { } error )
            {
                return new( null, error );
            }

            if ( !Reads( schema ) )
            {
                return new( null, LoadError.UnsupportedSchema );
            }

            var decoded = DecodeSchemaTwo( bytes );

            return decoded with { SchemaVersion = schema };
        }
        catch ( GeometryException )
        {
            return new( null, LoadError.InvalidGeometry );
        }
        catch ( JsonException )
        {
            return new( null, LoadError.InvalidJson );
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException or OverflowException or KeyNotFoundException )
        {
            return new( null, LoadError.InvalidDocument );
        }
    }

    /// <summary>What every schema checks first: a safe images folder, a revision, and the session's id and name.</summary>
    private static LoadError? Envelope( string assetsDir, long revision, InfoDto info )
    {
        if ( !SafeAssetsDirectory( assetsDir ) )
        {
            return LoadError.UnsafeAssetsDirectory;
        }

        return revision < 0 || info.Id == Guid.Empty || string.IsNullOrWhiteSpace( info.Name ) ? LoadError.InvalidDocument : null;
    }

    private static T Required<T>( T? value ) where T : class => value ?? throw new JsonException( "Null collection entry." );

    /// <summary>The envelope: the wrong kind is an error; the schema version is left to the caller, which knows the ones it reads.</summary>
    private static LoadError? Header( ReadOnlySpan<byte> bytes, out int schemaVersion )
    {
        schemaVersion = 0;
        var reader = new Utf8JsonReader( bytes );
        if ( !reader.Read( ) || reader.TokenType != JsonTokenType.StartObject )
        {
            throw new JsonException( );
        }

        string? kind = null;
        int? schema = null;
        while ( reader.Read( ) && reader.TokenType != JsonTokenType.EndObject )
        {
            if ( reader.TokenType != JsonTokenType.PropertyName )
            {
                throw new JsonException( );
            }

            var key = reader.GetString( );
            if ( !reader.Read( ) )
            {
                throw new JsonException( );
            }

            if ( key == TokenNames.Kind )
            {
                kind = reader.GetString( );
            }
            else if ( key == TokenNames.SchemaVersion )
            {
                if ( reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32( out var version ) )
                {
                    return LoadError.UnsupportedSchema;
                }

                schema = version;
            }

            reader.Skip( );
        }

        if ( kind is null || schema is null )
        {
            throw new JsonException( );
        }

        schemaVersion = schema.Value;

        return kind != StorageNames.WayscriberSession ? LoadError.WrongKind : null;
    }

    private static ToolsDto Tools( ToolSettings tools ) => new( tools.CurrentTool, tools.MinThickness, tools.MaxThickness, tools.SmoothingPasses,
        StoredStyles( tools ), ShapeWire.TextStyle( tools.Text ), tools.Polygon, tools.LastFill?.ToHex( ), tools.Arrow, Redaction: tools.Redaction,
        StampGlyph: tools.StampGlyph == StampGlyph.Check ? null : StampChoices.Value( tools.StampGlyph ),
        StampSize: tools.StampSize == StampLimits.DefaultSize ? null : tools.StampSize );

    /// <summary>The tools' styles as stored. A Stamp style nobody changed stays out, so a session that used no stamps reads as before.</summary>
    private static Dictionary<Tool, StyleDto> StoredStyles( ToolSettings tools )
    {
        var stamp = ToolSettings.Create( ).StyleFor( Tool.Stamp );
        var styles = tools.Styles.Where( pair => pair.Key != Tool.Stamp || pair.Value != stamp );

        return styles.ToDictionary( pair => pair.Key, pair => ShapeWire.Style( pair.Value ) );
    }

    /// <summary>Sessions saved while Shape Pen was a switch on the Pen open on the Shape Pen tool.</summary>
    private static ToolSettings Tools( ToolsDto dto )
    {
        var current = dto is { ShapePen: true, CurrentTool: Tool.Pen } ? Tool.ShapePen : dto.CurrentTool;

        return ToolSettings.FromSnapshot( current, RestoredStyles( dto ),
                ShapeWire.TextStyle( dto.Text ), dto.MinThickness, dto.MaxThickness, dto.SmoothingPasses ) with
        {
            StampGlyph = StampChoices.Parse( dto.StampGlyph ) ?? StampGlyph.Check,
            StampSize = ValidStampSize( dto.StampSize ),
            Polygon = dto.Polygon ?? new( PolygonGeneratorKind.Regular, 5 ),
            Arrow = dto.Arrow ?? new( ),
            Redaction = dto.Redaction ?? new( ),
            LastFill = dto.LastFill is null ? null : ShapeWire.Color( dto.LastFill )
        };
    }

    private static float ValidStampSize( float? stored )
    {
        var valid = stored is >= StampLimits.MinimumSize and <= StampLimits.MaximumSize;

        return valid ? stored!.Value : StampLimits.DefaultSize;
    }

    private static ImmutableDictionary<Tool, Style> RestoredStyles( ToolsDto dto )
    {
        var styles = dto.Styles.ToImmutableDictionary( pair => pair.Key, pair => ShapeWire.Style( Required( pair.Value ) ) );
        if ( !styles.ContainsKey( Tool.Stamp ) )
        {
            styles = styles.Add( Tool.Stamp, ToolSettings.Create( ).StyleFor( Tool.Stamp ) );
        }

        return styles;
    }

    /// <summary>
    /// The shapes of one file, each read once: its geometry from the pool, checked against its hash. A pool entry that no shape can use is
    /// reported, not refused, since only history might have needed it.
    /// </summary>
    private sealed class ShapeReader
    {
        private readonly Dictionary<string, JsonElement> _pool;

        private readonly Dictionary<string, GeometryDto> _geometries = new( StringComparer.Ordinal );

        private readonly Dictionary<string, Shape> _versions = new( StringComparer.Ordinal );

        private readonly ImmutableArray<HistoryWarning>.Builder _warnings = ImmutableArray.CreateBuilder<HistoryWarning>( );

        internal ShapeReader( Dictionary<string, JsonElement> pool )
        {
            _pool = pool;
            foreach ( var (hash, raw) in pool )
            {
                try
                {
                    var geometry = JsonSerializer.Deserialize( raw, SessionJson.Default.GeometryDto ) ?? throw new GeometryException( );
                    if ( WireHash.Of( WireHash.GeometryBytes( geometry ) ) != hash )
                    {
                        throw new GeometryException( );
                    }

                    _geometries.Add( hash, geometry );
                }
                catch ( Exception poolError ) when ( poolError is GeometryException or JsonException or ArgumentException or InvalidOperationException )
                {
                    _warnings.Add( new( null, "Invalid geometry pool entry" ) );
                }
            }
        }

        internal ImmutableArray<HistoryWarning> Warnings => _warnings.ToImmutable( );

        internal Shape Unpack( ShapeDto shape )
        {
            Required( shape );
            Required( shape.Style );
            Required( shape.Placement );
            var versionKey = WireHash.Of( JsonSerializer.SerializeToUtf8Bytes( shape, SessionJson.Default.ShapeDto ) );
            if ( _versions.TryGetValue( versionKey, out var existing ) )
            {
                return existing;
            }

            if ( !_geometries.TryGetValue( shape.Geometry, out var geometry ) )
            {
                if ( !_pool.TryGetValue( shape.Geometry, out var raw ) )
                {
                    throw new GeometryException( );
                }

                geometry = JsonSerializer.Deserialize( raw, SessionJson.Default.GeometryDto ) ?? throw new GeometryException( );
                if ( WireHash.Of( WireHash.GeometryBytes( geometry ) ) != shape.Geometry )
                {
                    throw new GeometryException( );
                }

                _geometries.Add( shape.Geometry, geometry );
            }

            var result = ShapeWire.Unpack( shape, geometry );
            _versions.Add( versionKey, result );

            return result;
        }
    }
}
