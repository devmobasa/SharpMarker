using SharpMarker.Config;
using SharpMarker.Interaction.Menus;
using SharpMarker.Services;

namespace SharpMarker.App;

internal static class RemoteCommands
{
    internal static IEnumerable<string> Names( ) => CommandSpecifications.All
        .Where( CommandArguments.CanCall )
        .SelectMany( command => new[] { command.Id.Value, command.Name } )
        .Concat( DaemonCommands.All.Select( command => command.Name ) )
        .Distinct( StringComparer.Ordinal );

    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors, TimeProvider time )
    {
        var request = new RemoteCommandRequest( RemoteRequestKind.Command, options.RemoteCommand, options.RemoteValue, options.RemoteOrigin,
            Program.Started, options.Wait, ReplyLanguage( options.Language ) );
        var reply = Request( paths, request, time );
        var text = CliText.For( options.Language );
        var message = reply.Message ?? Describe( options, reply.Code, text );

        WriteReply( options.Json, output, errors, reply, message );

        return ExitCode( reply.Code );
    }

    internal static string? ReplyLanguage( string? language )
    {
        language ??= UiLanguages.CanonicalSetting( Environment.GetEnvironmentVariable( UiLanguageNames.Override ) );
        if ( language is not UiLanguageNames.Automatic )
        {
            return language;
        }

        return ApplicationLanguages.Shipped.ForLaunch( language ).Resolve( UiLanguageNames.Automatic ).Resolution.Language;
    }

    internal static void WriteReply( bool json, TextWriter output, TextWriter errors, RemoteCommandReply reply, string message )
    {
        if ( json )
        {
            var code = CliOutput.Token( reply.Code );
            CliOutput.Write( output, new RemoteCommandReport( code, message, reply.Candidates ), context => context.RemoteCommandReport );

            return;
        }

        var destination = reply.Code == RemoteReplyCode.Done ? output : errors;
        destination.WriteLine( CliOutput.EscapeValue( message ) );
        foreach ( var candidate in reply.Candidates ?? [] )
        {
            destination.WriteLine( $"  {CliOutput.EscapeValue( candidate.Id )}\t{CliOutput.EscapeValue( candidate.Label )}" );
        }
    }

    internal static RemoteCommandReply Request( AppPaths paths, RemoteCommandRequest request, TimeProvider time, Action? pending = null ) => DaemonInstance
        .RequestRemoteAsync( paths.StateDirectory, request, time, CancellationToken.None, pending )
        .GetAwaiter( )
        .GetResult( );

    private static string Describe( LaunchOptions options, RemoteReplyCode code, CliText text ) => code switch
    {
        RemoteReplyCode.UnknownCommand => CliSuggestions.Describe(
            options.Language, CliCaption.UnknownCommand, options.RemoteCommand!, options.RemoteCommand!, Names( ) ),
        RemoteReplyCode.Done => text.Captions[CliCaption.RemoteDone],
        RemoteReplyCode.NotRunning => text.Captions[CliCaption.NoDaemon],
        RemoteReplyCode.InvalidRequest => text.Captions[CliCaption.RemoteInvalid],
        _ => text.Captions[CliCaption.RemoteUnavailable]
    };

    internal static int ExitCode( RemoteReplyCode code ) => code switch
    {
        RemoteReplyCode.Done => CliExit.Done,
        RemoteReplyCode.UnknownCommand or RemoteReplyCode.NotRunning or RemoteReplyCode.TargetMissing => CliExit.NotFound,
        RemoteReplyCode.InvalidRequest => CliExit.Usage,
        _ => CliExit.Failed
    };
}

internal sealed record RemoteCommandReport( string Code, string Message, SharpMarker.Interaction.Runtime.Host.ExternalCommandCandidate[]? Candidates )
{
    public int Version => CliOutput.Version;
}
