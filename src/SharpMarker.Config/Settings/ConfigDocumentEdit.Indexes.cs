using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.Config;

internal sealed partial class ConfigDocumentEdit
{
    private readonly int[] _lineStarts;

    private static int[] IndexLineStarts( byte[] source )
    {
        var starts = new int[source.Length + 1];
        var start = 0;
        for ( var position = 0; position < source.Length; position++ )
        {
            starts[position] = start;
            if ( source[position] == '\n' )
            {
                start = position + 1;
            }
        }

        starts[source.Length] = start;

        return starts;
    }

    /// <summary>Keep the first diagnostic's spelling for omitted members, with the original comparison rules for each lookup.</summary>
    private sealed class RepairPaths
    {
        internal HashSet<string> Exact { get; } = new( StringComparer.Ordinal );

        internal Dictionary<string, string> AtOrBelow { get; } = new( StringComparer.OrdinalIgnoreCase );

        internal RepairPaths( ImmutableArray<SettingsIssue> issues )
        {
            foreach ( var issue in issues )
            {
                if ( issue.Error == SettingsError.UnknownKey )
                {
                    continue;
                }

                Exact.Add( issue.Key );
                var path = issue.Key;
                while ( AtOrBelow.TryAdd( path, issue.Key ) )
                {
                    var separator = path.LastIndexOf( '.' );
                    if ( separator < 0 )
                    {
                        break;
                    }

                    path = path[..separator];
                }
            }
        }
    }

    /// <summary>Index each object's authored entries and effective names once, including the reader's binding aliases.</summary>
    private sealed class ObjectMembers
    {
        private readonly bool _bindings;

        private readonly Dictionary<string, List<ConfigSyntax.Entry>> _named = new( StringComparer.OrdinalIgnoreCase );

        private readonly Dictionary<string, List<ConfigSyntax.Entry>> _bindingIds = new( StringComparer.Ordinal );

        private readonly HashSet<string> _effectiveNames = new( StringComparer.OrdinalIgnoreCase );

        private readonly Dictionary<string, JsonElement> _previous = new( StringComparer.Ordinal );

        private readonly Dictionary<string, JsonElement> _saved = new( StringComparer.Ordinal );

        private readonly Dictionary<string, JsonPropertyInfo> _properties = new( StringComparer.OrdinalIgnoreCase );

        internal ObjectMembers( ConfigSyntax.Value node, string path, JsonElement previous, JsonElement saved, JsonTypeInfo? metadata )
        {
            _bindings = path == PropertyNames.Keybindings;
            if ( metadata is not null )
            {
                foreach ( var property in metadata.Properties.Where( property => property.Set is not null ) )
                {
                    _properties.Add( property.Name, property );
                }
            }

            foreach ( var entry in node.Entries )
            {
                var name = entry.Name!;
                var index = _named;
                if ( _bindings && ConfigReader.BindingId( name, out var id ) )
                {
                    name = id.Value;
                    index = _bindingIds;
                }

                if ( !index.TryGetValue( name, out var matches ) )
                {
                    matches = [];
                    index.Add( name, matches );
                }

                matches.Add( entry );
            }

            IndexEffectiveNames( previous, _previous );
            IndexEffectiveNames( saved, _saved );
        }

        private void IndexEffectiveNames( JsonElement value, Dictionary<string, JsonElement> values )
        {
            foreach ( var property in value.EnumerateObject( ) )
            {
                _effectiveNames.Add( property.Name );
                values.Add( property.Name, property.Value );
            }
        }

        internal JsonElement PreviousValue( string name ) => _previous.GetValueOrDefault( name );

        internal bool HasSavedMember( string name ) => _saved.ContainsKey( name );

        internal JsonTypeInfo? MemberType( string name )
        {
            if ( _properties.TryGetValue( name, out var property ) )
            {
                return ConfigJson.Default.GetTypeInfo( property.PropertyType );
            }

            return null;
        }

        /// <summary>A merge can introduce duplicates absent from the original issues and both normalized effective trees.</summary>
        internal string? DuplicateKnownName( string name )
        {
            if ( _properties.TryGetValue( name, out var property ) && MatchingEntries( name ).Count > 1 )
            {
                return property.Name;
            }

            return null;
        }

        internal List<ConfigSyntax.Entry> MatchingEntries( string name )
        {
            if ( _bindingIds.TryGetValue( name, out var bindings ) )
            {
                return bindings;
            }

            return _named.GetValueOrDefault( name ) ?? [];
        }

        internal bool HasEffectiveMember( string name )
        {
            if ( _bindings && ConfigReader.BindingId( name, out var id ) )
            {
                return _previous.ContainsKey( id.Value ) || _saved.ContainsKey( id.Value );
            }

            return _effectiveNames.Contains( name );
        }
    }
}
