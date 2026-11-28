using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

/// <summary><c>--doctor</c> prints what Wayscriber can use on this system, as text or with <c>--json</c> as JSON. It reports and always exits 0.</summary>
internal static class DoctorCommand
{
    /// <summary>The JSON goes to a terminal or a file, never into HTML, so chords such as <c>Ctrl+F1</c> and non-ASCII paths stay readable.</summary>
    private static readonly JsonWriterOptions Writing = new( ) { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="time">The clock the report is timed by, which the program hands over.</param>
    internal static int Run( LaunchOptions options, TextWriter output, TimeProvider time )
    {
        var report = AppDoctor
            .BuildAsync( time, CancellationToken.None )
            .GetAwaiter( )
            .GetResult( );

        output.Write( options.Json ? Json( report ) : DoctorTextReport.Format( report, new InvariantDoctorText( ) ) );

        return 0;
    }

    internal static string Json( DoctorReport report )
    {
        using var buffer = new MemoryStream( );
        using ( var writer = new Utf8JsonWriter( buffer, Writing ) )
        {
            JsonSerializer.Serialize( writer, report, DoctorJson.Default.DoctorReport );
        }

        return Encoding.UTF8.GetString( buffer.ToArray( ) ) + "\n";
    }
}
