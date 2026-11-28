using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Wire;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// The envelope every saved root starts with, before its geometry: its kind and schema, revision, session and image folder. It is read from
/// a bounded prefix, compressed or not, without decoding the rest, for lists and discovery that need no more than that.
/// </summary>
internal sealed record SessionEnvelope( long? Revision, InfoDto? Info, string? AssetsDir )
{
    /// <summary>How much of a root's start is read; every schema writes its envelope well within it.</summary>
    internal const int PrefixBytes = 64 * 1024;

    /// <summary>The envelope of the root at <paramref name="path"/>; none when its start is not a session this build reads.</summary>
    /// <exception cref="JsonException">The start of the root is not JSON, or a compressed root is damaged.</exception>
    internal static SessionEnvelope? Read( string path )
    {
        using var handle = NativeFiles.OpenRegular( path );
        try
        {
            return Parse( SessionFileCodec.ReadPrefix( handle, PrefixBytes, path ) );
        }
        catch ( InvalidDataException error )
        {
            throw new JsonException( "Damaged compressed session header.", error );
        }
    }

    /// <summary>
    /// The fields of the envelope that <paramref name="prefix"/> holds, read in the order every schema writes them; the session is read only
    /// after the kind and a schema this build reads.
    /// </summary>
    internal static SessionEnvelope? Parse( ReadOnlySpan<byte> prefix )
    {
        var reader = new Utf8JsonReader( prefix, isFinalBlock: false, state: default );
        var kind = false;
        var version = false;
        long? revision = null;
        InfoDto? info = null;
        while ( reader.Read( ) )
        {
            if ( reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1 )
            {
                continue;
            }

            var field = reader.GetString( );
            if ( !reader.Read( ) )
            {
                break;
            }

            if ( field == TokenNames.Kind )
            {
                kind = reader.TokenType == JsonTokenType.String && reader.GetString( ) == StorageNames.WayscriberSession;
            }
            else if ( field == TokenNames.SchemaVersion )
            {
                version = reader.TokenType == JsonTokenType.Number && reader.TryGetInt32( out var value ) && SessionCodec.Reads( value );
            }
            else if ( field == LocalNames.Revision && reader.TokenType == JsonTokenType.Number && reader.TryGetInt64( out var number ) )
            {
                revision = number;
            }
            else if ( field == LocalNames.Info && kind && version )
            {
                info = ReadInfo( ref reader );
            }
            else if ( field == LocalNames.AssetsDir && reader.TokenType == JsonTokenType.String )
            {
                return kind && version ? new( revision, info, reader.GetString( ) ) : null;
            }
        }

        return kind && version ? new( revision, info, null ) : null;
    }

    private static InfoDto? ReadInfo( ref Utf8JsonReader reader )
    {
        if ( !JsonDocument.TryParseValue( ref reader, out var header ) )
        {
            return null;
        }

        using ( header )
        {
            return header.RootElement.Deserialize( SessionJson.Default.InfoDto );
        }
    }
}

file static class LocalNames
{
    internal const string AssetsDir = "assetsDir";

    internal const string Info = "info";

    internal const string Revision = "revision";
}
