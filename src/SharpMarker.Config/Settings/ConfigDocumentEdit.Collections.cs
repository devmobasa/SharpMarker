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

    /// <summary>
    /// The stored template/profile collections are arrays; ids identify retained objects so their unknown fields survive. An entry that the
    /// reader could not use, or that repeats the id of a retained one, is nobody's to change or remove here and stays as written.
    /// </summary>
    private byte[] EditNamedArray( ConfigSyntax.Value node, JsonElement previous, JsonElement saved, string path, string indent )
    {
        var edits = new List<Edit>( );
        var additions = new List<string>( );
        var memberIndent = MemberIndent( node, indent );
        var named = ReadNamedEntries( node, path );
        var kept = SavedIds( saved );
        var removed = named
            .Where( entry => entry.Id is not null && !kept.Contains( entry.Id ) )
            .Select( entry => entry.Member )
            .ToHashSet( );
        var authored = IndexNamedEntries( named );
        var values = IndexNamedValues( previous );
        foreach ( var item in saved.EnumerateArray( ) )
        {
            var id = item.GetProperty( LocalNames.Id ).GetString( )!;
            if ( !authored.TryGetValue( id, out var entry ) )
            {
                additions.Add( Render( item, memberIndent ) );

                continue;
            }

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

    /// <summary>An array's entries in their order, each with the id the reader gives it; none for one that it cannot use.</summary>
    private List<(ConfigSyntax.Entry Member, string? Id)> ReadNamedEntries( ConfigSyntax.Value node, string path ) =>
    [
        .. node.Entries.Select( member => (member, ConfigReader.ReadNamedEntryId( ReadElement( member.Value ), path == LocalNames.RenderProfiles )) )
    ];

    private static HashSet<string> SavedIds( JsonElement saved ) => saved
        .EnumerateArray( )
        .Select( item => item.GetProperty( LocalNames.Id ).GetString( )! )
        .ToHashSet( StringComparer.Ordinal );

    private static Dictionary<string, (ConfigSyntax.Entry Member, int Index)> IndexNamedEntries( List<(ConfigSyntax.Entry Member, string? Id)> entries )
    {
        var result = new Dictionary<string, (ConfigSyntax.Entry, int)>( StringComparer.Ordinal );
        for ( var index = 0; index < entries.Count; index++ )
        {
            if ( entries[index].Id is { } id )
            {
                result.TryAdd( id, (entries[index].Member, index) );
            }
        }

        return result;
    }

    /// <summary>Adds the entries of the source that its reader could not use, exactly as written, to the end of the same arrays.</summary>
    private static byte[] AddUnusableEntries( byte[] full, byte[] source )
    {
        var authored = new ConfigDocumentEdit( source, [] );
        var root = authored._syntax.Parse( );
        foreach ( var path in new[] { LocalNames.BoardTemplates, LocalNames.RenderProfiles } )
        {
            var complete = new ConfigDocumentEdit( full, [] );
            var target = EffectiveArray( complete._syntax.Parse( ), path );
            var unusable = authored.UnusableTexts( EffectiveArray( root, path ), path, SavedIds( complete.ReadElement( target! ) ) );
            if ( unusable.Count > 0 )
            {
                var edits = new List<Edit>( );
                var indent = complete._indent + complete._indent;
                complete.FinishContainer( target!, indent, complete.MemberIndent( target!, indent ), unusable, edits, [] );
                full = complete.Apply( 0, full.Length, edits );
            }
        }

        return full;
    }

    private List<string> UnusableTexts( ConfigSyntax.Value? array, string path, HashSet<string> saved )
    {
        if ( array is null )
        {
            return [];
        }

        var entries = ReadNamedEntries( array, path );
        var used = IndexNamedEntries( entries );

        return
        [
            .. entries
                .Where( entry => entry.Id is null || saved.Contains( entry.Id ) && used[entry.Id].Member != entry.Member )
                .Select( entry => System.Text.Encoding.UTF8.GetString( _source, entry.Member.Start, entry.Member.Value.End - entry.Member.Start ) )
        ];
    }

    /// <summary>The array the reader takes for a named collection: the last one, among repeated sections and members.</summary>
    private static ConfigSyntax.Value? EffectiveArray( ConfigSyntax.Value root, string path )
    {
        var names = path.Split( '.' );

        return root.Entries
            .Where( entry => names[0].Equals( entry.Name, StringComparison.OrdinalIgnoreCase ) )
            .SelectMany( entry => entry.Value.Entries )
            .LastOrDefault( entry => names[1].Equals( entry.Name, StringComparison.OrdinalIgnoreCase ) && entry.Value.Kind == JsonTokenType.StartArray )
            ?.Value;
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
    internal const string BoardTemplates = UnusableEntries.BoardTemplates;

    internal const string RenderProfiles = UnusableEntries.RenderProfiles;

    internal const string Id = "id";
}
