using System.Globalization;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal static class CapturesCommand
{
    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors )
    {
        var recent = new CaptureRecents( paths ).Read( );
        var text = CliText.For( options.Language );
        if ( options.LatestCapture )
        {
            if ( recent.IsEmpty )
            {
                return CliOutput.Fail( options.Json, CliErrorCode.Unavailable, text.Captions[CliCaption.NoCaptures], CliExit.NotFound, errors, output );
            }

            return Show( recent[0], options.Json, output, errors, text );
        }

        if ( options.Json )
        {
            CliOutput.Write( output, new CaptureListing( [.. recent] ), context => context.CaptureListing );

            return CliExit.Done;
        }

        if ( recent.IsEmpty )
        {
            output.WriteLine( text.Captions[CliCaption.NoCaptures] );
        }

        foreach ( var capture in recent )
        {
            WriteCapture( capture, output, text );
        }

        return CliExit.Done;
    }

    private static int Show( RecentCapture capture, bool json, TextWriter output, TextWriter errors, CliText text )
    {
        if ( json )
        {
            try
            {
                var marks = capture.Bundle is { } bundle ? AskCommand.ReadMarks( bundle.Marks ) : ( JsonElement? ) null;
                var report = new LatestCaptureReport( capture.CapturedAt, capture.Path, capture.Drawings, capture.App, capture.Window,
                    capture.Bundle?.Bundle, capture.Path, marks );

                CliOutput.Write( output, report, context => context.LatestCaptureReport );
            }
            catch ( Exception error ) when ( error is IOException or JsonException or UnauthorizedAccessException )
            {
                return CliOutput.Fail( true, CliErrorCode.Refused, text.Captions[CliCaption.QuestionSaveFailed], CliExit.Failed, errors, output );
            }
        }
        else
        {
            WriteCapture( capture, output, text );
            if ( capture.Bundle is { } bundle )
            {
                output.WriteLine( CliOutput.EscapeValue( bundle.Bundle ) );
            }
        }

        return CliExit.Done;
    }

    private static void WriteCapture( RecentCapture capture, TextWriter output, CliText text )
    {
        var time = capture.CapturedAt.ToString( LocalNames.RoundTrip, CultureInfo.InvariantCulture );
        var drawings = text.Captions[capture.Drawings ? CliCaption.CaptureDrawings : CliCaption.CaptureClean];
        var source = capture.Window ?? capture.App ?? text.Captions[CliCaption.CaptureSourceUnknown];

        output.WriteLine( text.Format( CliCaption.CaptureRow, time, CliOutput.EscapeValue( capture.Path ), CliOutput.EscapeValue( source ), drawings ) );
    }
}

internal sealed record CaptureListing( RecentCapture[] Captures )
{
    public int Version => CliOutput.Version;
}

internal sealed record LatestCaptureReport( DateTimeOffset CapturedAt, string Path, bool Drawings, string? App, string? Window,
    string? Bundle, string Image, JsonElement? Marks )
{
    public int Version => CliOutput.Version;
}

file static class LocalNames
{
    internal const string RoundTrip = "O";
}
