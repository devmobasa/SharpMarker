using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Services.Import;

namespace SharpMarker.App;

internal static class WayscriberReport
{
    private const string SectionWildcard = ".*";

    private const string HomeAlias = "~";

    internal static void Write( WayscriberImportResult report, LaunchOptions options, WayscriberText text, TextWriter output, string home )
    {
        home = Path.TrimEndingDirectorySeparator( Path.GetFullPath( home ) );
        foreach ( var area in Enum.GetValues<ImportArea>( ) )
        {
            var entries = report.Entries.Where( entry => entry.Area == area ).ToArray( );
            output.WriteLine( AreaSummary( area, entries, text ) );
            WriteEntries( entries, options.Verbose, text, output, home );
        }

        var missing = report.Entries.Count( entry => entry.Disposition == ImportDisposition.Missing );
        if ( missing > 0 )
        {
            output.WriteLine( text.MissingSummary( missing ) );
        }

        output.WriteLine( text.Summary( report.ImportedSessions, report.ImportedShapes, options.DryRun ) );
        output.WriteLine( text.Caption( WayscriberCaption.Details ) );
    }

    /// <summary>Says why an import stopped before it read anything. No entries precede it, so it names both paths itself.</summary>
    internal static void WriteRefusal( ImportDestinationException refusal, bool verbose, WayscriberText text, TextWriter output, string home )
    {
        home = Path.TrimEndingDirectorySeparator( Path.GetFullPath( home ) );
        var destination = verbose ? refusal.Destination : HomePath( refusal.Destination, home );
        var other = verbose ? refusal.Other : HomePath( refusal.Other, home );
        output.WriteLine( text.DestinationRefusal( refusal.IsLink, Escape( destination ), Escape( other ) ) );
    }

    private static string AreaSummary( ImportArea area, ImportEntry[] entries, WayscriberText text )
    {
        var caption = AreaCaption( area );
        var counts = Enum.GetValues<ImportDisposition>( )
            .Select( disposition => text.Disposition( disposition ) + " " + entries.Count( entry => entry.Disposition == disposition ) );

        return text.Caption( caption ) + ": " + string.Join( ", ", counts );
    }

    private static WayscriberCaption AreaCaption( ImportArea area )
    {
        switch ( area )
        {
            case ImportArea.Settings:
                return WayscriberCaption.Settings;
            case ImportArea.Keybindings:
                return WayscriberCaption.Keybindings;
            case ImportArea.Sessions:
                return WayscriberCaption.Sessions;
            default:
                throw new ArgumentOutOfRangeException( nameof( area ) );
        }
    }

    private static void WriteEntries( ImportEntry[] entries, bool verbose, WayscriberText text, TextWriter output, string home )
    {
        if ( verbose )
        {
            foreach ( var entry in entries )
            {
                output.WriteLine( EntryLine( entry, text, verbose: true ) );
            }

            return;
        }

        var visible = entries
            .Where( IsCompactEntry )
            .GroupBy( CompactGroupKey );
        foreach ( var group in visible )
        {
            var entry = group.First( );
            var count = group.Count( );
            if ( count > 1 )
            {
                entry = group.Key with { Source = group.Key.Source + " ×" + count.ToString( CultureInfo.InvariantCulture ) };
            }

            entry = entry with { Source = HomePath( entry.Source, home ), Target = HomePath( entry.Target ?? "", home ) };
            output.WriteLine( EntryLine( entry, text, verbose: false ) );
        }
    }

    private static string HomePath( string path, string home )
    {
        if ( path == home )
        {
            return HomeAlias;
        }

        var prefix = Path.EndsInDirectorySeparator( home ) ? home : home + Path.DirectorySeparatorChar;
        if ( path.StartsWith( prefix, StringComparison.Ordinal ) )
        {
            return HomeAlias + Path.DirectorySeparatorChar + path[prefix.Length..];
        }

        return path;
    }

    private static ImportEntry CompactGroupKey( ImportEntry entry )
    {
        if ( entry is not { Area: ImportArea.Settings, Disposition: ImportDisposition.Skipped } )
        {
            return entry;
        }

        var separator = entry.Source.LastIndexOf( '.' );
        if ( separator < 0 )
        {
            return entry;
        }

        return new( entry.Source[..separator] + SectionWildcard, null, ImportDisposition.Skipped ) { Area = ImportArea.Settings };
    }

    private static bool IsCompactEntry( ImportEntry entry ) => entry.Disposition switch
    {
        ImportDisposition.Missing => false,
        ImportDisposition.Mapped => entry.Shapes is not null || entry.TranslatedColorName is not null,
        _ => true
    };

    private static string EntryLine( ImportEntry entry, WayscriberText text, bool verbose )
    {
        var line = text.Disposition( entry.Disposition ) + "\t" + Escape( entry.Source );
        if ( entry.Shapes is { } shapes && !verbose )
        {
            return line + "\t" + text.ShapeCount( shapes );
        }

        line += "\t" + Escape( entry.Target ) + "\t" + Escape( ReadableValue( entry.Value ) );
        if ( entry.Shapes is { } count )
        {
            line += "\t" + text.ShapeCount( count );
        }

        if ( entry.TranslatedColorName is { } name )
        {
            line += "\t" + text.TranslatedColor( Escape( name ) );
        }

        if ( entry.Disposition == ImportDisposition.Invalid )
        {
            line += "\t" + text.Caption( ProblemCaption( entry.Problem ) );
        }

        return line.TrimEnd( '\t' );
    }

    private static WayscriberCaption ProblemCaption( ImportProblem problem ) => problem switch
    {
        ImportProblem.FileAccess => WayscriberCaption.FileAccess,
        ImportProblem.Destination => WayscriberCaption.DestinationFailed,
        _ => WayscriberCaption.InvalidData
    };

    private static string ReadableValue( string? value )
    {
        if ( value is null )
        {
            return "";
        }

        using var json = JsonDocument.Parse( value );
        var root = json.RootElement;
        if ( root.ValueKind == JsonValueKind.Array && root.GetArrayLength( ) > 0 )
        {
            return ReadableItems( root );
        }

        return ReadableElement( root );
    }

    private static string ReadableElement( JsonElement value ) => value.ValueKind switch
    {
        JsonValueKind.String => ReadableString( value.GetString( )! ),
        JsonValueKind.Array => "[" + ReadableItems( value ) + "]",
        JsonValueKind.Object => "{" + ReadableProperties( value ) + "}",
        _ => value.GetRawText( )
    };

    private static string ReadableItems( JsonElement value )
    {
        var items = value
            .EnumerateArray( )
            .Select( ReadableElement );

        return string.Join( ", ", items );
    }

    private static string ReadableProperties( JsonElement value )
    {
        var properties = value
            .EnumerateObject( )
            .Select( ReadableProperty );

        return string.Join( ", ", properties );
    }

    private static string ReadableProperty( JsonProperty property ) => ReadableString( property.Name ) + ": " + ReadableElement( property.Value );

    private static string ReadableString( string value )
    {
        if ( value.Length == 0 || value != value.Trim( ) || value.Any( NeedsQuotes ) )
        {
            return "\"" + JsonEncodedText.Encode( value, JavaScriptEncoder.UnsafeRelaxedJsonEscaping ) + "\"";
        }

        return value;
    }

    private static bool NeedsQuotes( char value ) => char.IsControl( value ) || value is ',' or '"' or '\\' or '[' or ']' or '{' or '}';

    private static string Escape( string? value )
    {
        var result = new StringBuilder( );
        foreach ( var character in value ?? "" )
        {
            result.Append( character switch
            {
                '\r' => "\\r",
                '\n' => "\\n",
                '\t' => "\\t",
                _ when char.IsControl( character ) => "\\u" + (( int ) character).ToString( "x4", CultureInfo.InvariantCulture ),
                _ => character.ToString( )
            } );
        }

        return result.ToString( );
    }
}
