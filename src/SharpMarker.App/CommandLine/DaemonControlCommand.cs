using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.App;

internal static class DaemonControlCommand
{
    internal static int Run( LaunchOptions options, AppPaths paths, DaemonControl control, TimeSpan? stopReplyBudget, TextWriter errors )
    {
        try
        {
            if ( DaemonInstance.RequestControl( paths.StateDirectory, control, Program.Started, options.CommandName, stopReplyBudget ) )
            {
                if ( options.Json )
                {
                    CliOutput.Write( Console.Out, new CliSuccess( ), context => context.CliSuccess );
                }

                return CliExit.Done;
            }

            var message = CliText.For( options.Language ).Captions[CliCaption.NoDaemon];

            return CliOutput.Fail( options.Json, CliErrorCode.NotRunning, message, CliExit.NotFound, errors );
        }
        catch ( InvalidOperationException error ) when ( control == DaemonControl.Stop && error.InnerException is OperationCanceledException )
        {
            var reason = WayscriberText.For( options.Language ).Caption( WayscriberCaption.ShutdownUnconfirmed );
            var next = CliText.For( options.Language ).Captions[CliCaption.StopUnconfirmed];

            return CliOutput.Fail( options.Json, CliErrorCode.Unavailable, CliOutput.WithNextStep( reason, next ), CliExit.Failed, errors );
        }
    }
}
