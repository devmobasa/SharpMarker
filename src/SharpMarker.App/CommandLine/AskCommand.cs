using System.Globalization;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal static class AskCommand
{
    private const string MarksProperty = "marks";

    private const string UnnumberedProperty = "unnumbered";

    internal static RemoteCommandRequest RequestFor( LaunchOptions options ) => new( RemoteRequestKind.Question, Origin: options.RemoteOrigin,
        Wait: true, Language: RemoteCommands.ReplyLanguage( options.Language ),
        Question: new( options.Question!, options.QuestionTarget, options.QuestionTimeout, options.QuestionNow )
        { ReportPending = !options.Json && !options.QuestionNow } );

    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors, TimeProvider time )
    {
        var reply = RemoteCommands.Request( paths, RequestFor( options ), time, WaitingNotice( options, errors ) );

        return WriteReply( reply, options, output, errors );
    }

    internal static Action? WaitingNotice( LaunchOptions options, TextWriter errors )
    {
        if ( options.Json || options.QuestionNow )
        {
            return null;
        }

        var text = CliText.For( options.Language );

        return ( ) =>
        {
            errors.WriteLine( text.Captions[CliCaption.QuestionWaiting] );
            errors.Flush( );
        };
    }

    internal static int WriteReply( RemoteCommandReply reply, LaunchOptions options, TextWriter output, TextWriter errors )
    {
        var text = CliText.For( options.Language );
        if ( reply is { Code: RemoteReplyCode.Done, Data: { } data } )
        {
            try
            {
                var bundle = data.Deserialize( CliJson.Default.CaptureBundle );
                if ( bundle is not null )
                {
                    return WriteBundle( bundle, options.Json, output, text );
                }
            }
            catch ( Exception error ) when ( error is JsonException or IOException or UnauthorizedAccessException )
            {
                reply = new( RemoteReplyCode.Refused );
            }
        }

        var code = reply.Code == RemoteReplyCode.Done ? RemoteReplyCode.Unavailable : reply.Code;
        var message = reply.Message ?? Describe( code, text );
        if ( options.Json )
        {
            var report = new QuestionReport( null, null, null, code == RemoteReplyCode.Cancelled, CliOutput.Token( code ), message );
            CliOutput.Write( output, report, context => context.QuestionReport );
        }
        else
        {
            errors.WriteLine( CliOutput.EscapeValue( message ) );
        }

        return RemoteCommands.ExitCode( code );
    }

    private static int WriteBundle( CaptureBundle bundle, bool json, TextWriter output, CliText text )
    {
        var summary = string.Format( CultureInfo.InvariantCulture, text.Captions[CliCaption.QuestionSaved], bundle.MarkCount );
        if ( json )
        {
            using var stream = File.OpenRead( bundle.Marks );
            var (marks, unnumbered) = ReadMarkArrays( stream );

            var report = new QuestionReport( bundle.Bundle, bundle.Image, marks, false, null, summary ) { Unnumbered = unnumbered };

            CliOutput.Write( output, report, context => context.QuestionReport );
        }
        else
        {
            output.WriteLine( CliOutput.EscapeValue( bundle.Bundle ) );
            output.WriteLine( summary );
        }

        return CliExit.Done;
    }

    internal static JsonElement ReadMarks( Stream stream ) => ReadMarkArrays( stream ).Marks;

    private static (JsonElement Marks, JsonElement? Unnumbered) ReadMarkArrays( Stream stream )
    {
        using var manifest = JsonDocument.Parse( stream );
        var root = manifest.RootElement;
        if ( root.ValueKind != JsonValueKind.Object || !root.TryGetProperty( MarksProperty, out var marks ) || marks.ValueKind != JsonValueKind.Array )
        {
            throw new JsonException( );
        }

        if ( !root.TryGetProperty( UnnumberedProperty, out var unnumbered ) )
        {
            return (marks.Clone( ), null);
        }

        if ( unnumbered.ValueKind != JsonValueKind.Array )
        {
            throw new JsonException( );
        }

        return (marks.Clone( ), unnumbered.Clone( ));
    }

    private static string Describe( RemoteReplyCode code, CliText text ) => text.Captions[code switch
    {
        RemoteReplyCode.Cancelled => CliCaption.QuestionCancelled,
        RemoteReplyCode.TimedOut => CliCaption.QuestionTimedOut,
        RemoteReplyCode.RemoteControlDisabled => CliCaption.QuestionControlDisabled,
        RemoteReplyCode.QuestionBusy => CliCaption.QuestionBusy,
        RemoteReplyCode.Refused => CliCaption.QuestionSaveFailed,
        RemoteReplyCode.NotRunning => CliCaption.NoDaemon,
        RemoteReplyCode.InvalidRequest => CliCaption.RemoteInvalid,
        _ => CliCaption.QuestionUnavailable
    }];
}

internal sealed record QuestionReport( string? Bundle, string? Image, JsonElement? Marks, bool Cancelled, string? Code, string Message )
{
    [System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
    public JsonElement? Unnumbered { get; init; }

    public int Version => CliOutput.Version;
}
