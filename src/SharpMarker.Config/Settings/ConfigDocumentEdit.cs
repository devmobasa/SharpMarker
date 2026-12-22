using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.Config;

/// <summary>Splices known settings into authored JSON; the final read-back guards every edit before publication.</summary>
internal sealed partial class ConfigDocumentEdit
{
    private readonly byte[] _source;

    private readonly ConfigSyntax _syntax;

    private readonly RepairPaths _repairs;

    private readonly string _indent;

    private readonly string _newline;

    private sealed record Edit( int Start, int End, byte[] Bytes );

    private ConfigDocumentEdit( byte[] source, ImmutableArray<SettingsIssue> issues, ConfigDocumentEdit? layout = null )
    {
        _source = source;
        _syntax = new( source );
        _repairs = layout?._repairs ?? new RepairPaths( issues );
        _lineStarts = IndexLineStarts( source );
        _indent = layout?._indent ?? DetectIndent( source );
        _newline = layout?._newline ?? DetectNewline( source );
    }

    /// <summary>
    /// The authored document with the saved settings in it. Where they cannot be spliced in, it is a complete new document, to which the
    /// entries that the reader could not use are added as they were written, so that no save drops one.
    /// </summary>
    internal static byte[] Write( byte[] source, AppConfig saved )
    {
        var full = ConfigReader.Write( saved );
        var spliced = Splice( source, full );
        if ( spliced is not null )
        {
            return spliced;
        }

        try
        {
            return AddUnusableEntries( full, source );
        }
        catch ( JsonException )
        {
            return full;
        }
    }

    /// <summary>The document with every setting of <paramref name="full"/> spliced in; none when it does not read back as exactly that.</summary>
    private static byte[]? Splice( byte[] source, byte[] full )
    {
        try
        {
            var loaded = ConfigReader.Read( source );
            using var desired = JsonDocument.Parse( full );
            var remaining = RepairableIssueCount( loaded );
            for ( var pass = 0; pass < LocalNames.MaximumEditPasses; pass++ )
            {
                var result = EditPass( source, loaded, desired.RootElement );
                if ( pass > 0 && result.Length > source.Length )
                {
                    return null;
                }

                var readBack = ConfigReader.Read( result );
                if ( !ConfigReader.Write( readBack.Value! ).AsSpan( ).SequenceEqual( full ) )
                {
                    return null;
                }

                var count = RepairableIssueCount( readBack );
                if ( count == 0 )
                {
                    return result;
                }

                if ( count >= remaining )
                {
                    return null;
                }

                source = result;
                loaded = readBack;
                remaining = count;
            }

            return null;
        }
        catch ( Exception error ) when ( error is JsonException or InvalidOperationException or ArgumentException )
        {
            return null;
        }
    }

    /// <summary>The issues that a save resolves. An unknown key stays as it is, and so does an entry that the reader could not use.</summary>
    private static int RepairableIssueCount( SettingsReadResult<AppConfig> loaded ) =>
        UnusableEntries.Outside( loaded.Issues ).Count( issue => issue.Error != SettingsError.UnknownKey );

    private static byte[] EditPass( byte[] source, SettingsReadResult<AppConfig> loaded, JsonElement desired )
    {
        using var previous = JsonDocument.Parse( ConfigReader.Write( loaded.Value! ) );
        var editor = new ConfigDocumentEdit( source, loaded.Issues );
        var root = editor._syntax.Parse( );
        var changed = editor.EditObject( root, previous.RootElement, desired, "", "", ConfigJson.Default.AppConfig );

        return editor.Apply( 0, source.Length, [new( root.Start, root.End, changed )] );
    }

    private byte[] EditObject( ConfigSyntax.Value node, JsonElement previous, JsonElement saved, string path, string indent, JsonTypeInfo? metadata )
    {
        var edits = new List<Edit>( );
        var removed = new HashSet<ConfigSyntax.Entry>( );
        var additions = new List<string>( );
        var memberIndent = MemberIndent( node, indent );
        var members = new ObjectMembers( node, path, previous, saved, metadata );
        foreach ( var property in saved.EnumerateObject( ) )
        {
            var key = ChildPath( path, property.Name );
            var matches = members.MatchingEntries( property.Name );
            var before = members.PreviousValue( property.Name );
            if ( matches.Count == 0 )
            {
                if ( !SameValue( before, property.Value ) || NeedsRepair( key ) )
                {
                    additions.Add( Quote( property.Name ) + ": " + Render( property.Value, memberIndent ) );
                }

                continue;
            }

            var kept = matches[^1];
            var replacement = EditMember( matches, before, property.Value, key, memberIndent, members.MemberType( property.Name ) );
            edits.Add( new( kept.Value.Start, kept.Value.End, replacement ) );
            if ( kept.Name != property.Name )
            {
                edits.Add( new( kept.Start, kept.NameEnd, Encoding.UTF8.GetBytes( Quote( property.Name ) ) ) );
            }

            var effectiveArray = EffectiveNamedArray( matches, property.Value, key );
            foreach ( var earlier in matches.SkipLast( 1 ) )
            {
                removed.Add( earlier );
                var commentsMoved = CommentsMoveWithMember( earlier, property.Value, effectiveArray );
                RemoveEntry( earlier, edits, commentsMoved );
            }
        }

        RemoveMissing( members, previous, path, memberIndent, edits, removed );
        RepairOmitted( node, members, path, memberIndent, edits, removed );
        FinishContainer( node, indent, memberIndent, additions, edits, removed );

        return Apply( node.Start, node.End, edits );
    }

    private byte[] EditMember( List<ConfigSyntax.Entry> matches, JsonElement previous, JsonElement saved, string path, string indent,
        JsonTypeInfo? metadata )
    {
        var node = matches[^1].Value;
        if ( saved.ValueKind == JsonValueKind.Object )
        {
            var objects = matches
                .Where( entry => entry.Value.Kind == JsonTokenType.StartObject )
                .ToList( );
            if ( objects.Count > 0 && matches.Count > 1 )
            {
                var combined = EditCombinedObjects( objects, previous, saved, path, indent, metadata );
                if ( node.Kind == JsonTokenType.StartObject )
                {
                    return combined;
                }

                return PrependComments( node, combined );
            }

            if ( node.Kind == JsonTokenType.StartObject )
            {
                return EditObject( node, AsObject( previous ), saved, path, indent, metadata );
            }
        }

        var namedArray = EffectiveNamedArray( matches, saved, path );
        if ( namedArray is not null )
        {
            var edited = EditNamedArray( namedArray.Value, previous, saved, path, indent );

            return namedArray.Value == node ? edited : PrependComments( node, edited );
        }

        var authored = ReadElement( node );
        if ( SameValue( previous, saved ) && SameValue( authored, saved ) && !NeedsRepair( path ) )
        {
            return _source[node.Start..node.End];
        }

        return Encoding.UTF8.GetBytes( CommentsWithin( node.FirstComment, node.EndComment ) + Render( saved, indent ) );
    }

    private byte[] PrependComments( ConfigSyntax.Value node, byte[] replacement )
    {
        var comments = Encoding.UTF8.GetBytes( CommentsWithin( node.FirstComment, node.EndComment ) );

        return [.. comments, .. replacement];
    }

    private void RemoveMissing( ObjectMembers members, JsonElement previous, string path, string indent,
        List<Edit> edits, HashSet<ConfigSyntax.Entry> removed )
    {
        foreach ( var property in previous.EnumerateObject( ) )
        {
            if ( members.HasSavedMember( property.Name ) )
            {
                continue;
            }

            var matches = members.MatchingEntries( property.Name );
            RemoveOmittedMember( matches, property.Value, ChildPath( path, property.Name ), property.Name, indent,
                members.MemberType( property.Name ), edits, removed );
        }
    }

    /// <summary>Normalization can omit an optional section entirely; its reported invalid leaves still need repair.</summary>
    private void RepairOmitted( ConfigSyntax.Value node, ObjectMembers members, string path, string indent, List<Edit> edits,
        HashSet<ConfigSyntax.Entry> removed )
    {
        foreach ( var entry in node.Entries )
        {
            if ( members.HasEffectiveMember( entry.Name! ) || removed.Contains( entry ) )
            {
                continue;
            }

            var authoredPath = ChildPath( path, entry.Name! );
            var name = members.DuplicateKnownName( entry.Name! );
            if ( _repairs.AtOrBelow.TryGetValue( authoredPath, out var issueKey ) )
            {
                name = CanonicalOmittedName( path, entry.Name!, issueKey );
            }

            if ( name is null )
            {
                continue;
            }

            var matches = members.MatchingEntries( name );
            if ( matches.Count == 0 )
            {
                // An issue without a matching authored member cannot be repaired at this level.
                continue;
            }

            if ( entry != matches[^1] )
            {
                continue;
            }

            if ( !_repairs.AtOrBelow.ContainsKey( authoredPath ) && matches.All( match => match.Value.Kind == JsonTokenType.Null ) )
            {
                RemoveShadowedNulls( matches, edits, removed );

                continue;
            }

            RemoveOmittedMember( matches, AsObject( default ), ChildPath( path, name ), name, indent, members.MemberType( name ), edits, removed );
        }
    }

    /// <summary>Null is a valid nullable winner even when normalization omits it; carry the earlier members' comments.</summary>
    private void RemoveShadowedNulls( List<ConfigSyntax.Entry> matches, List<Edit> edits, HashSet<ConfigSyntax.Entry> removed )
    {
        foreach ( var earlier in matches.SkipLast( 1 ) )
        {
            removed.Add( earlier );
            RemoveEntry( earlier, edits );
        }
    }

    /// <summary>Clear known descendants recursively; an omitted optional section can still own unknown authored children.</summary>
    private void RemoveOmittedMember( List<ConfigSyntax.Entry> matches, JsonElement previous, string path, string name, string indent,
        JsonTypeInfo? metadata, List<Edit> edits, HashSet<ConfigSyntax.Entry> removed )
    {
        if ( matches.Count == 0 )
        {
            return;
        }

        var hasObjects = matches.Any( entry => entry.Value.Kind == JsonTokenType.StartObject );
        var keepObject = false;
        if ( hasObjects )
        {
            var replacement = EditMember( matches, AsObject( previous ), AsObject( default ), path, indent, metadata );
            using var document = JsonDocument.Parse( replacement,
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip } );
            keepObject = document.RootElement.EnumerateObject( ).Any( );
            if ( keepObject )
            {
                var kept = matches[^1];
                edits.Add( new( kept.Value.Start, kept.Value.End, replacement ) );
                if ( kept.Name != name )
                {
                    edits.Add( new( kept.Start, kept.NameEnd, Encoding.UTF8.GetBytes( Quote( name ) ) ) );
                }
            }
        }

        foreach ( var entry in matches )
        {
            if ( keepObject && entry == matches[^1] )
            {
                continue;
            }

            removed.Add( entry );
            RemoveEntry( entry, edits, commentsMoved: keepObject && entry.Value.Kind == JsonTokenType.StartObject );
        }
    }

    private static string CanonicalOmittedName( string path, string name, string issue )
    {
        if ( path == PropertyNames.Keybindings && ConfigReader.BindingId( name, out var id ) )
        {
            return id.Value;
        }

        if ( path == PropertyNames.Keybindings )
        {
            return name;
        }

        var offset = path.Length == 0 ? 0 : path.Length + 1;

        return issue[offset..].Split( '.' )[0];
    }

    private bool NeedsRepair( string path ) => _repairs.Exact.Contains( path );

    private static bool SameValue( JsonElement left, JsonElement right ) => left.ValueKind != JsonValueKind.Undefined && JsonElement.DeepEquals( left, right );

    private static string ChildPath( string parent, string name ) => parent.Length == 0 ? name : parent + "." + name;

    private static JsonElement AsObject( JsonElement value )
    {
        if ( value.ValueKind == JsonValueKind.Object )
        {
            return value;
        }

        using var empty = JsonDocument.Parse( "{}" );

        return empty.RootElement.Clone( );
    }

    private JsonElement ReadElement( ConfigSyntax.Value value )
    {
        using var document = JsonDocument.Parse( _source.AsMemory( value.Start, value.End - value.Start ),
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip } );

        return document.RootElement.Clone( );
    }
}

file static class LocalNames
{
    internal const int MaximumEditPasses = 3;
}
