using System.Buffers;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed record PreviewRecoverySnapshot( long Revision, Session Drawing, string? FilePath, bool HasChanges )
{
    // The Windows writer records every checkpoint's role and path. The Mac writer records the role and default path for discarded
    // untitled drawings, and records the drawing's own path for named drawings.
    internal bool? IsDefault { get; init; }

    internal bool Discarded { get; init; }

    internal PreviewRecoverySnapshot? ArchiveSource { get; init; }

    internal StoredSession? Retained { get; init; }

    internal ImmutableDictionary<AssetId, byte[]> NewAssets { get; init; } = ImmutableDictionary<AssetId, byte[]>.Empty;
}

internal static class PreviewRecoveryCodec
{
    internal static byte[] Encode( PreviewRecoverySnapshot snapshot )
    {
        ValidateMetadata( snapshot.Revision, snapshot.FilePath, snapshot.IsDefault, snapshot.Discarded, snapshot.HasChanges );
        var drawing = EncodeDrawing( snapshot.Drawing, RecoveryAssetsDirectory, DateTimeOffset.UtcNow );
        if ( drawing.LongLength > StorageLimits.SessionRootBytes )
        {
            throw new InvalidDataException( $"Recovery drawing exceeds the {StorageLimits.SessionRootBytes}-byte limit." );
        }

        var buffer = new ArrayBufferWriter<byte>( drawing.Length + MetadataInitialCapacityBytes );
        using var writer = new Utf8JsonWriter( buffer );
        writer.WriteStartObject( );
        writer.WriteString( KindProperty, Kind );
        writer.WriteNumber( VersionProperty, Version );
        writer.WriteNumber( RevisionProperty, snapshot.Revision );
        writer.WriteString( FilePathProperty, snapshot.FilePath );
        writer.WriteBoolean( HasChangesProperty, snapshot.HasChanges );
        if ( snapshot.IsDefault is { } isDefault )
        {
            writer.WriteBoolean( "isDefault", isDefault );
        }

        if ( snapshot.Discarded )
        {
            writer.WriteBoolean( "discarded", true );
        }

        writer.WritePropertyName( DrawingProperty );
        writer.WriteRawValue( drawing, skipInputValidation: true );
        writer.WriteEndObject( );
        writer.Flush( );

        return buffer.WrittenSpan.ToArray( );
    }

    internal static byte[] EncodeDrawing( Session drawing, string assetsDirectory, DateTimeOffset savedAt ) => OperatingSystem.IsWindows( )
        ? SessionCodec.Encode( drawing, 0, assetsDirectory, savedAt, DrawingDefaultLimits.MaximumUndoLimit )
        : SessionCodec.Encode( drawing, 0, assetsDirectory, savedAt );

    internal static PreviewRecoverySnapshot Decode( byte[] bytes )
    {
        var wire = JsonSerializer.Deserialize( bytes, PreviewRecoveryJson.Default.RecoveryFile );
        if ( wire is null || wire.Kind != Kind || wire.Version != Version )
        {
            throw new InvalidDataException( "Unrecognized recovery file." );
        }

        ValidateMetadata( wire.Revision, wire.FilePath, wire.IsDefault, wire.Discarded, wire.HasChanges );
        if ( wire.Drawing.Length > StorageLimits.SessionRootBytes )
        {
            throw new InvalidDataException( $"Recovery drawing exceeds the {StorageLimits.SessionRootBytes}-byte limit." );
        }

        var decoded = SessionCodec.Decode( bytes.AsSpan( wire.Drawing.Start, wire.Drawing.Length ) );
        using var stored = decoded.Value;
        if ( stored is null || !decoded.Success || !decoded.HistoryWarnings.IsEmpty )
        {
            throw new InvalidDataException( "Invalid recovery drawing or history." );
        }

        return new( wire.Revision, stored.Session, wire.FilePath, wire.HasChanges ) { IsDefault = wire.IsDefault, Discarded = wire.Discarded };
    }

    private static void ValidateMetadata( long revision, string? path, bool? isDefault, bool discarded, bool hasChanges )
    {
        if ( revision < 0 || isDefault.HasValue && path is null || discarded && (!isDefault.HasValue || hasChanges) ||
             path is not null && (!Path.IsPathFullyQualified( path ) || path.Length > MaximumPathCharacters) )
        {
            throw new InvalidDataException( "Invalid recovery revision or drawing path." );
        }
    }

    internal const long MaximumFileBytes = StorageLimits.SessionRootBytes + MetadataAllowanceBytes;

    private const long MetadataAllowanceBytes = 1024 * 1024;

    private const int MaximumPathCharacters = 8192;

    private const int MetadataInitialCapacityBytes = 1024;

    private const string KindProperty = "kind";

    private const string VersionProperty = "version";

    private const string RevisionProperty = "revision";

    private const string FilePathProperty = "filePath";

    private const string HasChangesProperty = "hasChanges";

    private const string DrawingProperty = "drawing";

    private const string Kind = "wayscriber-mac-recovery";

    private const int Version = 1;

    private const string RecoveryAssetsDirectory = "drawing.assets";
}

internal sealed record RecoveryFile( string Kind, int Version, long Revision, string? FilePath, bool HasChanges, RecoveryDrawingRange Drawing,
    bool? IsDefault = null, bool Discarded = false );

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( RecoveryFile ) )]
internal sealed partial class PreviewRecoveryJson : JsonSerializerContext;

// The portable drawing codec reads directly from the original UTF-8 input, without a DOM or a UTF-16 round trip.
[JsonConverter( typeof( RecoveryDrawingRangeConverter ) )]
internal readonly record struct RecoveryDrawingRange( int Start, int Length );

internal sealed class RecoveryDrawingRangeConverter : JsonConverter<RecoveryDrawingRange>
{
    public override RecoveryDrawingRange Read( ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options )
    {
        if ( reader.TokenType != JsonTokenType.StartObject )
        {
            throw new JsonException( "A recovery drawing must be an object." );
        }

        var start = checked(( int ) reader.TokenStartIndex);
        reader.Skip( );

        return new( start, checked(( int ) reader.BytesConsumed - start) );
    }

    public override void Write( Utf8JsonWriter writer, RecoveryDrawingRange value, JsonSerializerOptions options ) =>
        throw new NotSupportedException( "Recovery drawing ranges are read directly from the input." );
}
