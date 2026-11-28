using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.Config;

internal sealed partial class ConfigDocumentEdit
{
    /// <summary>Repeated sections merge in reader order. Carry their unknown fields and trivia into the surviving section.</summary>
    private byte[] EditCombinedObjects( List<ConfigSyntax.Entry> matches, JsonElement previous, JsonElement saved, string path, string indent,
        JsonTypeInfo? metadata )
    {
        using var stream = new MemoryStream( );
        stream.Write( "{"u8 );
        var needsComma = false;
        foreach ( var entry in matches )
        {
            if ( needsComma && entry.Value.Entries.Count > 0 )
            {
                stream.Write( ","u8 );
            }

            stream.Write( _source.AsSpan( entry.Value.Start + 1, entry.Value.End - entry.Value.Start - 2 ) );
            var last = entry.Value.Entries.LastOrDefault( );
            if ( last is not null )
            {
                needsComma = last.Comma < 0;
            }
        }

        stream.Write( "}"u8 );
        var editor = new ConfigDocumentEdit( stream.ToArray( ), [], this );
        var combined = editor._syntax.Parse( );

        return editor.EditObject( combined, previous, saved, path, indent, metadata );
    }

    private static ConfigSyntax.Entry? EffectiveNamedArray( List<ConfigSyntax.Entry> matches, JsonElement saved, string path )
    {
        if ( saved.ValueKind != JsonValueKind.Array || path is not (LocalNames.BoardTemplates or LocalNames.RenderProfiles) )
        {
            return null;
        }

        // A later non-array duplicate is rejected by the reader and leaves the last array effective.
        return matches.LastOrDefault( entry => entry.Value.Kind == JsonTokenType.StartArray );
    }

    private static bool CommentsMoveWithMember( ConfigSyntax.Entry earlier, JsonElement saved, ConfigSyntax.Entry? effectiveArray )
    {
        if ( saved.ValueKind == JsonValueKind.Object )
        {
            return earlier.Value.Kind == JsonTokenType.StartObject;
        }

        return earlier == effectiveArray;
    }

    /// <summary>The stored template/profile collections are arrays; ids identify retained objects so their unknown fields survive.</summary>
    private byte[] EditNamedArray( ConfigSyntax.Value node, JsonElement previous, JsonElement saved, string path, string indent )
    {
        var edits = new List<Edit>( );
        var removed = node.Entries.ToHashSet( );
        var additions = new List<string>( );
        var memberIndent = MemberIndent( node, indent );
        var authored = IndexNamedEntries( node, path );
        var values = IndexNamedValues( previous );
        foreach ( var item in saved.EnumerateArray( ) )
        {
            var id = item.GetProperty( LocalNames.Id ).GetString( )!;
            if ( !authored.TryGetValue( id, out var entry ) )
            {
                additions.Add( Render( item, memberIndent ) );

                continue;
            }

            removed.Remove( entry.Member );
            var before = values.GetValueOrDefault( id );
            var key = ChildPath( path, entry.Index.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
            JsonTypeInfo metadata = path == LocalNames.RenderProfiles ? ConfigJson.Default.RenderProfileConfig : ConfigJson.Default.BoardTemplateConfig;
            var bytes = EditObject( entry.Member.Value, AsObject( before ), item, key, memberIndent, metadata );
            edits.Add( new( entry.Member.Value.Start, entry.Member.Value.End, bytes ) );
        }

        foreach ( var entry in removed )
        {
            RemoveEntry( entry, edits );
        }

        FinishContainer( node, indent, memberIndent, additions, edits, removed );

        return Apply( node.Start, node.End, edits );
    }

    private Dictionary<string, (ConfigSyntax.Entry Member, int Index)> IndexNamedEntries( ConfigSyntax.Value node, string path )
    {
        var result = new Dictionary<string, (ConfigSyntax.Entry, int)>( StringComparer.Ordinal );
        for ( var index = 0; index < node.Entries.Count; index++ )
        {
            var member = node.Entries[index];
            var id = ConfigReader.ReadNamedEntryId( ReadElement( member.Value ), path == LocalNames.RenderProfiles );
            if ( id is not null )
            {
                result.TryAdd( id, (member, index) );
            }
        }

        return result;
    }

    private static Dictionary<string, JsonElement> IndexNamedValues( JsonElement previous )
    {
        var result = new Dictionary<string, JsonElement>( StringComparer.Ordinal );
        if ( previous.ValueKind != JsonValueKind.Array )
        {
            return result;
        }

        foreach ( var value in previous.EnumerateArray( ) )
        {
            var id = value.GetProperty( LocalNames.Id ).GetString( )!;
            result.TryAdd( id, value );
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string BoardTemplates = "boards.templates";

    internal const string RenderProfiles = RenderProfileNames.Section + "." + RenderProfileNames.ProfilesKey;

    internal const string Id = "id";
}
