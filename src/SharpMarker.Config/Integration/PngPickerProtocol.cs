using System.Text;
using System.Text.Json;

namespace SharpMarker.Config;

/// <summary>One line the fallback file dialog helper writes to its standard output.</summary>
public abstract record PngPickerMessage
{
    private PngPickerMessage( )
    {
    }

    /// <summary>The dialog is about to open; from now on the wait for the person is unbounded.</summary>
    public sealed record Ready : PngPickerMessage;

    /// <summary>A file was chosen: its local path, as data, and the name the dialog showed.</summary>
    public sealed record Selected( string Path, string DisplayName ) : PngPickerMessage;

    /// <summary>The person closed the dialog without choosing a file.</summary>
    public sealed record Cancelled : PngPickerMessage;

    /// <summary>The dialog could not be shown or answered.</summary>
    public sealed record Failed( string Reason ) : PngPickerMessage;

    /// <summary>
    /// The companion window is closing while it still owns this clipboard text. An X11 selection ends with its process, so
    /// the owner republishes the text once the companion has exited.
    /// </summary>
    public sealed record ClipboardHandoff( string Text ) : PngPickerMessage;
}

/// <summary>
/// The companion helper's standard output: one JSON object per line, each with an <c>event</c> of <c>ready</c>,
/// <c>selected</c> (with <c>path</c> and <c>name</c>), <c>cancelled</c>, <c>failed</c> (with <c>reason</c>) or
/// <c>clipboard</c> (with <c>text</c>). JSON escaping keeps paths with newlines, quotes or any other character on one line, as data.
/// </summary>
public static class PngPickerProtocol
{
    /// <summary>The command-line switch that runs the executable as the helper.</summary>
    public const string HelperSwitch = "--pick-png";

    /// <summary>The most standard output the helper may write in all; more is a protocol failure.</summary>
    public const int MaximumOutputBytes = 16 * 1024;

    /// <summary>
    /// Completes when the helper's standard input ends. The overlay holds that pipe open, writing nothing, for as long
    /// as it waits for the answer, so its end means the overlay is gone, even when it was killed or crashed.
    /// </summary>
    public static async Task WaitForEndOfInputAsync( Stream input, CancellationToken cancellationToken )
    {
        ArgumentNullException.ThrowIfNull( input );
        var buffer = new byte[256];
        try
        {
            while ( await input
                        .ReadAsync( buffer, cancellationToken )
                        .ConfigureAwait( false ) >
                    0 )
            {
            }
        }
        catch ( IOException )
        {
            // A broken pipe ends the input as well.
        }
    }

    /// <summary>One line, without its newline.</summary>
    public static string Write( PngPickerMessage message )
    {
        ArgumentNullException.ThrowIfNull( message );
        using var buffer = new MemoryStream( );
        using ( var json = new Utf8JsonWriter( buffer ) )
        {
            json.WriteStartObject( );
            switch ( message )
            {
                case PngPickerMessage.Ready:
                    json.WriteString( LocalNames.Event, "ready" );

                    break;
                case PngPickerMessage.Selected selected:
                    json.WriteString( LocalNames.Event, "selected" );
                    json.WriteString( LocalNames.Path, selected.Path );
                    json.WriteString( JsonFields.Name, selected.DisplayName );

                    break;
                case PngPickerMessage.Cancelled:
                    json.WriteString( LocalNames.Event, "cancelled" );

                    break;
                case PngPickerMessage.Failed failed:
                    json.WriteString( LocalNames.Event, "failed" );
                    json.WriteString( LocalNames.Reason, failed.Reason );

                    break;
                case PngPickerMessage.ClipboardHandoff handoff:
                    json.WriteString( LocalNames.Event, "clipboard" );
                    json.WriteString( LocalNames.Text, handoff.Text );

                    break;
                default:
                    throw new ArgumentOutOfRangeException( nameof( message ), message, "Unknown helper message." );
            }

            json.WriteEndObject( );
        }

        return Encoding.UTF8.GetString( buffer.ToArray( ) );
    }

    /// <summary>
    /// Whether <paramref name="line"/> is meant as a protocol line: the helper writes only JSON objects, so a line that
    /// does not start with <c>{</c> is other output, such as a GLib debug message, and carries no answer.
    /// </summary>
    public static bool IsProtocolLine( string line )
    {
        ArgumentNullException.ThrowIfNull( line );

        return line.StartsWith( '{' );
    }

    /// <summary>Reads one line; <see langword="null"/> for anything that is not a well-formed message.</summary>
    public static PngPickerMessage? Read( string line )
    {
        ArgumentNullException.ThrowIfNull( line );
        try
        {
            using var document = JsonDocument.Parse( line );
            var root = document.RootElement;
            if ( root.ValueKind != JsonValueKind.Object || !TryString( root, "event", out var kind ) )
            {
                return null;
            }

            return kind switch
            {
                TokenNames.Ready => new PngPickerMessage.Ready( ),
                LocalNames.Cancelled => new PngPickerMessage.Cancelled( ),
                LocalNames.Selected when TryString( root, "path", out var path ) && path.StartsWith( '/' ) && TryString( root, "name", out var name ) =>
                    new PngPickerMessage.Selected( path, name ),
                TokenNames.Failed when TryString( root, "reason", out var reason ) => new PngPickerMessage.Failed( reason ),
                TokenNames.Clipboard when TryString( root, "text", out var text ) && text.Length > 0 => new PngPickerMessage.ClipboardHandoff( text ),
                _ => null,
            };
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    private static bool TryString( JsonElement element, string name, out string value )
    {
        value = element.TryGetProperty( name, out var property ) && property.ValueKind == JsonValueKind.String
            ? property.GetString( ) ?? string.Empty
            : string.Empty;

        return property.ValueKind == JsonValueKind.String;
    }
}

file static class LocalNames
{
    internal const string Cancelled = "cancelled";

    internal const string Event = "event";

    internal const string Path = "path";

    internal const string Reason = "reason";

    internal const string Selected = "selected";

    internal const string Text = "text";
}
