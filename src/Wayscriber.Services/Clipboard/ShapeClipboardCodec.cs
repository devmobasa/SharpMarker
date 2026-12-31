using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Images;
using Wayscriber.Services.Wire;

namespace Wayscriber.Services.Clipboard;

public sealed record ClipboardAsset( AssetInfo Metadata, ReadOnlyMemory<byte> Bytes );

public sealed record ShapeClipboardContent( Guid Instance, long Generation, ImmutableArray<Shape> Shapes, ImmutableArray<ClipboardAsset> Assets );

public sealed record ShapeClipboardRead( ShapeClipboardContent? Value, WorkerNotice? Failure );

public static class ShapeClipboardCodec
{
    // wl-clipboard treats any MIME containing json as text and then offers the same bytes under plain-text aliases.
    public const string Mime = "application/x-wayscriber-shapes";

    public const int MaximumBytes = 32 * 1024 * 1024;

    public const int MaximumShapes = 10_000;

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    public static bool IsShapesMime( string? mime ) => mime is Mime;

    /// <summary>Recognizes the JSON envelope without constructing shape DTOs or decoding geometry and image assets.</summary>
    public static bool IsShapesPayload( ReadOnlySpan<byte> bytes )
    {
        if ( !TryTrimEnvelope( ref bytes ) )
        {
            return false;
        }

        try
        {
            var reader = new Utf8JsonReader( bytes );

            return HasShapesKind( ref reader );
        }
        catch ( JsonException )
        {
            return false;
        }
    }

    /// <summary>Reads the instance and generation of a shapes envelope without decoding shapes, geometry or image assets.</summary>
    public static bool TryReadIdentity( ReadOnlySpan<byte> bytes, out Guid instance, out long generation )
    {
        instance = default;
        generation = 0;
        if ( bytes.IsEmpty || bytes.Length > MaximumBytes || !TryTrimEnvelope( ref bytes ) )
        {
            return false;
        }

        try
        {
            var reader = new Utf8JsonReader( bytes );
            if ( TryReadIdentity( ref reader, out instance, out generation ) )
            {
                return true;
            }
        }
        catch ( JsonException )
        {
        }

        instance = default;
        generation = 0;

        return false;
    }

    private static bool TryTrimEnvelope( ref ReadOnlySpan<byte> bytes )
    {
        bytes = bytes.TrimStart( " \t\r\n"u8 );

        return bytes.StartsWith( "{"u8 );
    }

    private static bool TryReadIdentity( ref Utf8JsonReader reader, out Guid instance, out long generation )
    {
        instance = default;
        generation = 0;
        if ( !reader.Read( ) || reader.TokenType != JsonTokenType.StartObject )
        {
            return false;
        }

        var state = new IdentityEnvelope( );
        while ( reader.Read( ) )
        {
            if ( reader.TokenType == JsonTokenType.EndObject )
            {
                instance = state.Instance;
                generation = state.Generation;

                return state.IsComplete && !reader.Read( );
            }

            if ( !TryReadIdentityProperty( ref reader, ref state ) )
            {
                return false;
            }
        }

        return false;
    }

    private static bool TryReadIdentityProperty( ref Utf8JsonReader reader, ref IdentityEnvelope state )
    {
        if ( reader.ValueTextEquals( TokenNames.Kind ) )
        {
            return TryReadShapesKind( ref reader, ref state );
        }

        if ( reader.ValueTextEquals( TokenNames.SchemaVersion ) )
        {
            return TryReadSchemaVersion( ref reader, ref state );
        }

        if ( reader.ValueTextEquals( LocalNames.InstanceId ) )
        {
            return TryReadInstanceId( ref reader, ref state );
        }

        if ( reader.ValueTextEquals( LocalNames.Generation ) )
        {
            return TryReadGeneration( ref reader, ref state );
        }

        if ( !reader.Read( ) )
        {
            return false;
        }

        reader.Skip( );

        return true;
    }

    private static bool TryReadShapesKind( ref Utf8JsonReader reader, ref IdentityEnvelope state )
    {
        if ( state.HasKind || !reader.Read( ) || reader.TokenType != JsonTokenType.String || !reader.ValueTextEquals( LocalNames.WayscriberShapes ) )
        {
            return false;
        }

        state.HasKind = true;

        return true;
    }

    private static bool TryReadSchemaVersion( ref Utf8JsonReader reader, ref IdentityEnvelope state )
    {
        if ( state.HasVersion || !reader.Read( ) || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32( out var version ) || version != 1 )
        {
            return false;
        }

        state.HasVersion = true;

        return true;
    }

    private static bool TryReadInstanceId( ref Utf8JsonReader reader, ref IdentityEnvelope state )
    {
        if ( state.HasInstance || !reader.Read( ) || reader.TokenType != JsonTokenType.String || !reader.TryGetGuid( out var id ) || id == Guid.Empty )
        {
            return false;
        }

        state.HasInstance = true;
        state.Instance = id;

        return true;
    }

    private static bool TryReadGeneration( ref Utf8JsonReader reader, ref IdentityEnvelope state )
    {
        if ( state.HasGeneration || !reader.Read( ) || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64( out var value ) || value < 1 )
        {
            return false;
        }

        state.HasGeneration = true;
        state.Generation = value;

        return true;
    }

    private struct IdentityEnvelope
    {
        public bool HasKind;

        public bool HasVersion;

        public bool HasInstance;

        public bool HasGeneration;

        public Guid Instance;

        public long Generation;

        public readonly bool IsComplete => HasKind && HasVersion && HasInstance && HasGeneration;
    }

    private static bool HasShapesKind( ref Utf8JsonReader reader )
    {
        if ( !reader.Read( ) || reader.TokenType != JsonTokenType.StartObject )
        {
            return false;
        }

        var shapes = false;
        while ( reader.Read( ) )
        {
            if ( reader.TokenType == JsonTokenType.EndObject )
            {
                return shapes && !reader.Read( );
            }

            var kind = reader.ValueTextEquals( TokenNames.Kind );
            if ( !reader.Read( ) )
            {
                return false;
            }

            if ( kind )
            {
                shapes = reader.TokenType == JsonTokenType.String && reader.ValueTextEquals( LocalNames.WayscriberShapes );
            }

            reader.Skip( );
        }

        return false;
    }

    public static byte[] Encode( ShapeClipboardContent content, CancellationToken stop )
    {
        Validate( content, stop );
        var pool = new Dictionary<string, JsonElement>( StringComparer.Ordinal );
        var shapes = content
            .Shapes.Select( shape =>
            {
                var geometry = ShapeWire.Geometry( shape );
                var key = WireHash.Of( WireHash.GeometryBytes( geometry ) );
                pool.TryAdd( key, JsonSerializer.SerializeToElement( geometry, SessionJson.Default.GeometryDto ) );

                return ShapeWire.Pack( shape, key );
            } )
            .ToArray( );

        var assets = content
            .Assets.Select( asset => new ClipboardAssetDto( asset.Metadata.Id.Sha256Hex, asset.Metadata.MediaType, asset.Metadata.Width, asset.Metadata.Height,
                BackingBytes( asset.Bytes ) ) )
            .ToArray( );

        var dto = new ShapeClipboardDto( LocalNames.WayscriberShapes, 1, content.Instance, content.Generation, shapes, pool,
            assets );

        var bytes = JsonSerializer.SerializeToUtf8Bytes( dto, SessionJson.Default.ShapeClipboardDto );
        if ( bytes.Length > MaximumBytes )
        {
            throw new ArgumentException( "Selection too large to copy" );
        }

        return bytes;
    }

    public static ShapeClipboardRead Decode( ReadOnlySpan<byte> bytes, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( bytes.IsEmpty || bytes.Length > MaximumBytes )
        {
            return new( null, WorkerNoticeId.ShapeClipboardByteLimit );
        }

        try
        {
            var dto = JsonSerializer.Deserialize( bytes, SessionJson.Default.ShapeClipboardDto ) ?? throw new JsonException( );
            if ( dto is { Kind: not LocalNames.WayscriberShapes } or { SchemaVersion: not 1 } )
            {
                return new( null, WorkerNoticeId.ShapeClipboardFormatUnsupported );
            }

            stop.ThrowIfCancellationRequested( );
            if ( dto.Shapes.Length > MaximumShapes || dto.Assets.Length > ImageSceneEdits.MaximumRetainedAssets )
            {
                return new( null, WorkerNoticeId.ShapeClipboardObjectLimit );
            }

            var geometries = dto.GeometryPool.ToDictionary( pair => pair.Key, pair =>
            {
                var geometry = JsonSerializer.Deserialize( pair.Value, SessionJson.Default.GeometryDto ) ?? throw new JsonException( );
                if ( WireHash.Of( WireHash.GeometryBytes( geometry ) ) != pair.Key )
                {
                    throw new ArgumentException( "Clipboard geometry hash does not match" );
                }

                return geometry;
            } );

            var shapes = dto
                .Shapes.Select( shape => ShapeWire.Unpack( shape, geometries[shape.Geometry] ) )
                .ToImmutableArray( );

            var assets = dto
                .Assets.Select( asset =>
                    new ClipboardAsset( new( new( asset.Id ), asset.MediaType, asset.Width, asset.Height, asset.Data.Length ), asset.Data ) )
                .ToImmutableArray( );

            var content = new ShapeClipboardContent( dto.InstanceId, dto.Generation, shapes, assets );
            Validate( content, stop );

            return new( content, null );
        }
        catch ( Exception error ) when ( error is JsonException
                                            or ArgumentException
                                            or InvalidOperationException
                                            or KeyNotFoundException
                                            or OverflowException
                                            or NullReferenceException )
        {
            return new( null, WorkerNoticeId.ShapeClipboardDamaged );
        }
    }

    private static void Validate( ShapeClipboardContent content, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( content.Shapes.Length > MaximumShapes || content.Assets.Length > ImageSceneEdits.MaximumRetainedAssets )
        {
            throw new ArgumentException( "Selection exceeds the clipboard object limit" );
        }

        if ( content.Instance == Guid.Empty ||
             content.Generation < 1 ||
             content.Shapes.IsDefaultOrEmpty ||
             content.Assets.IsDefault ||
             content.Assets.Sum( asset => ( long ) asset.Bytes.Length ) > MaximumBytes )
        {
            throw new ArgumentException( "Invalid clipboard selection" );
        }

        foreach ( var asset in content.Assets )
        {
            stop.ThrowIfCancellationRequested( );
            if ( IsAdmitted( asset ) )
            {
                continue;
            }

            if ( asset.Bytes.IsEmpty || asset.Metadata.Bytes != asset.Bytes.Length || WireHash.Of( asset.Bytes.Span ) != asset.Metadata.Id.Sha256Hex )
            {
                throw new ArgumentException( "Clipboard image hash does not match" );
            }

            var admitted = ImageImporter.Admit( asset.Bytes.ToArray( ), stop );
            if ( admitted.Asset is not { } image ||
                 image.Width != asset.Metadata.Width ||
                 image.Height != asset.Metadata.Height ||
                 asset.Metadata.MediaType != image.MediaType )
            {
                throw new ArgumentException( "Clipboard image metadata does not match its pixels" );
            }
        }

        stop.ThrowIfCancellationRequested( );
        var metadata = content.Assets.ToImmutableDictionary( asset => asset.Metadata.Id, asset => asset.Metadata );
        var largestCallout = content.Shapes.Max( shape => Kinds
                                                              .For( shape )
                                                              .Inspect( shape, metadata )
                                                              .CalloutNumber ??
                                                          0 );

        var scene = Scene.Create( "Clipboard" ) with { Shapes = content.Shapes, NextCallout = checked(largestCallout + 1) };
        if ( !DocumentValidator.ValidatePage( scene, metadata, Kinds )
                .IsEmpty )
        {
            throw new ArgumentException( "Invalid clipboard shapes" );
        }
    }

    private static bool IsAdmitted( ClipboardAsset asset ) =>
        !asset.Bytes.IsEmpty &&
        TryGetFullArray( asset.Bytes, out var array ) &&
        AdmittedImages.Matches( array, asset.Metadata );

    private static byte[] BackingBytes( ReadOnlyMemory<byte> bytes ) =>
        TryGetFullArray( bytes, out var array ) ? array : bytes.ToArray( );

    private static bool TryGetFullArray( ReadOnlyMemory<byte> bytes, out byte[] array )
    {
        if ( MemoryMarshal.TryGetArray( bytes, out var segment ) &&
             segment.Array is { } backing &&
             segment.Offset == 0 &&
             segment.Count == backing.Length )
        {
            array = backing;

            return true;
        }

        array = [];

        return false;
    }
}

file static class LocalNames
{
    internal const string Generation = "generation";

    internal const string InstanceId = "instanceId";

    internal const string WayscriberShapes = "wayscriber.shapes";
}
