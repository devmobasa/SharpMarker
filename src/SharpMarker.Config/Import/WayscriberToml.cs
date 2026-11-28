using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

/// <summary>Reads the value syntax Wayscriber writes: scalars, arrays, inline tables and array tables. No file access or evaluation.</summary>
internal sealed class WayscriberToml( string source )
{
    internal const int MaximumDepth = 32;

    private readonly JsonObject _root = new( );

    private int _position;

    internal static JsonObject Parse( string source ) => new WayscriberToml( source ).Read( );

    private JsonObject Read( )
    {
        var table = _root;
        while ( MoveToValue( ) )
        {
            if ( Take( '[' ) )
            {
                var array = Take( '[' );
                var names = Key( ']' );
                Expect( ']' );
                if ( array )
                {
                    Expect( ']' );
                }

                table = Table( names, array );
            }
            else
            {
                var names = Key( '=' );
                Expect( '=' );
                Add( table, names, Value( Depth( table ) + names.Length ) );
            }

            EndLine( );
        }

        return _root;
    }

    private string[] Key( char delimiter )
    {
        var names = new List<string>( );
        while ( true )
        {
            RequireDepth( names.Count + 1 );
            Spaces( );
            if ( Peek is '"' or '\'' )
            {
                names.Add( Quoted( ) );
            }
            else
            {
                var start = _position;
                while ( char.IsAsciiLetterOrDigit( Peek ) || Peek is '_' or '-' )
                {
                    _position++;
                }

                if ( start == _position )
                {
                    throw Invalid( );
                }

                names.Add( source[start.._position] );
            }

            Spaces( );
            if ( !Take( '.' ) )
            {
                if ( Peek != delimiter )
                {
                    throw Invalid( );
                }

                return names.ToArray( );
            }
        }
    }

    private JsonObject Table( string[] names, bool array )
    {
        var table = _root;
        for ( var index = 0; index < names.Length; index++ )
        {
            RequireDepth( Depth( table ) + 1 );
            var name = names[index];
            if ( array && index == names.Length - 1 )
            {
                RequireDepth( Depth( table ) + 2 );
                table[name] ??= new JsonArray( );
                var items = table[name] as JsonArray;
                if ( items is null )
                {
                    throw Invalid( );
                }

                var item = new JsonObject( );
                items.Add( ( JsonNode ) item );

                return item;
            }

            table[name] ??= new JsonObject( );
            var node = table[name];
            if ( node is JsonArray entries )
            {
                node = entries.LastOrDefault( );
            }

            var next = node as JsonObject;
            if ( next is null )
            {
                throw Invalid( );
            }

            table = next;
        }

        return table;
    }

    private void Add( JsonObject table, string[] names, JsonNode? value )
    {
        foreach ( var name in names[..^1] )
        {
            table[name] ??= new JsonObject( );
            var next = table[name] as JsonObject;
            if ( next is null )
            {
                throw Invalid( );
            }

            table = next;
        }

        if ( table.ContainsKey( names[^1] ) )
        {
            throw Invalid( );
        }

        table.Add( names[^1], value );
    }

    private JsonNode Value( int depth )
    {
        Spaces( );
        RequireDepth( depth );

        if ( Peek is '"' or '\'' )
        {
            return JsonValue.Create( Quoted( ) )!;
        }

        if ( Take( '[' ) )
        {
            var values = new JsonArray( );
            MoveToValue( );
            while ( !Take( ']' ) )
            {
                values.Add( Value( depth + 1 ) );
                MoveToValue( );
                if ( !Take( ',' ) )
                {
                    Expect( ']' );

                    break;
                }

                MoveToValue( );
            }

            return values;
        }

        if ( Take( '{' ) )
        {
            var fields = new JsonObject( );
            Spaces( );
            while ( !Take( '}' ) )
            {
                var names = Key( '=' );
                Expect( '=' );
                Add( fields, names, Value( depth + names.Length ) );
                Spaces( );
                if ( !Take( ',' ) )
                {
                    Expect( '}' );

                    break;
                }
            }

            return fields;
        }

        return Scalar( );
    }

    private JsonNode Scalar( )
    {
        var start = _position;
        while ( Peek != '\0' && !char.IsWhiteSpace( Peek ) && Peek is not (',' or ']' or '}' or '#') )
        {
            _position++;
        }

        var token = source[start.._position].Replace( "_", "", StringComparison.Ordinal );
        if ( bool.TryParse( token, out var flag ) )
        {
            return JsonValue.Create( flag )!;
        }

        if ( long.TryParse( token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer ) )
        {
            return JsonValue.Create( integer )!;
        }

        if ( double.TryParse( token, NumberStyles.Float, CultureInfo.InvariantCulture, out var number ) && double.IsFinite( number ) )
        {
            return JsonValue.Create( number )!;
        }

        throw Invalid( );
    }

    private static int Depth( JsonNode node )
    {
        var depth = 0;
        while ( node.Parent is { } parent )
        {
            depth++;
            node = parent;
        }

        return depth;
    }

    private void RequireDepth( int depth )
    {
        if ( depth > MaximumDepth )
        {
            throw Invalid( );
        }
    }

    private string Quoted( )
    {
        var quote = Peek;
        var start = _position++;
        var escaped = false;
        while ( Peek is not ('\0' or '\r' or '\n') )
        {
            var value = source[_position++];
            if ( value == quote && !escaped )
            {
                if ( quote == '\'' )
                {
                    return source[(start + 1)..(_position - 1)];
                }

                try
                {
                    return JsonSerializer.Deserialize( source[start.._position], ConfigJson.Default.String )!;
                }
                catch ( JsonException )
                {
                    throw Invalid( );
                }
            }

            escaped = quote == '"' && value == '\\' && !escaped;
        }

        throw Invalid( );
    }

    private char Peek => _position < source.Length ? source[_position] : '\0';

    private bool Take( char value )
    {
        if ( Peek != value )
        {
            return false;
        }

        _position++;

        return true;
    }

    private void Expect( char value )
    {
        Spaces( );
        if ( !Take( value ) )
        {
            throw Invalid( );
        }
    }

    private void Spaces( )
    {
        while ( Peek is ' ' or '\t' )
        {
            _position++;
        }
    }

    private bool MoveToValue( )
    {
        while ( true )
        {
            Spaces( );
            if ( Take( '#' ) )
            {
                while ( Peek is not ('\0' or '\r' or '\n') )
                {
                    _position++;
                }
            }

            if ( Peek is not ('\r' or '\n') )
            {
                return Peek != '\0';
            }

            _position++;
        }
    }

    private void EndLine( )
    {
        Spaces( );
        if ( Peek is not ('\0' or '\r' or '\n' or '#') )
        {
            throw Invalid( );
        }
    }

    private FormatException Invalid( ) => new( _position.ToString( CultureInfo.InvariantCulture ) );
}
