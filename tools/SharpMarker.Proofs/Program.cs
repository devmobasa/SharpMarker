using SharpMarker.Tooling;

namespace SharpMarker.Proofs;

internal static class Program
{
    internal static async Task<int> Main( string[] args )
    {
        try
        {
            if ( args is [Compositors.KwinInput.Option, var inputSocket] )
            {
                return Compositors.KwinInput.Run( inputSocket );
            }

            if ( args is [LocalNames.P0SessionLock, var socket] )
            {
                return Spikes.SessionLock.Run( socket );
            }

            if ( args is [LocalNames.P0Keyboard, var keyboardSocket] )
            {
                if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_PROOF_COMPOSITOR" ) == "kwin" )
                {
                    return Compositors.KwinInput.Run( keyboardSocket, keyboard: true );
                }

                return Spikes.HoldKeyboard.Run( keyboardSocket );
            }

            if ( args is [LocalNames.P1Monitors, var monitorSocket] )
            {
                return Spikes.MonitorSurfaces.Run( monitorSocket );
            }

            if ( args is [] or [LocalNames.Help or LocalNames.H] or [LocalNames.List] )
            {
                Console.WriteLine( ProofCatalog.Help );

                return 0;
            }

            if ( args.Length < 2 )
            {
                throw new ArgumentException( "A group and a proof name are required.\n\n" + ProofCatalog.Help );
            }

            var proof = ProofCatalog.Find( args[0], args[1] );
            if ( args is [_, _, LocalNames.Help or LocalNames.H] )
            {
                Console.WriteLine( ProofCatalog.Usage( proof ) );

                return 0;
            }

            var arguments = new CommandArguments( args[2..], [.. ProofCatalog.Common, .. proof.Required, .. proof.Optional], proof.Flags );
            foreach ( var option in proof.Required.Prepend( ProofOptions.OutputOption ) )
            {
                arguments.Require( option );
            }

            var options = new ProofOptions( arguments, Root( ) );
            Directory.CreateDirectory( options.Output );
            using var stop = new CancellationTokenSource( );
            Console.CancelKeyPress += ( _, cancel ) =>
            {
                cancel.Cancel = true;
                stop.Cancel( );
            };

            var facts = await proof
                .Run( options, stop.Token )
                .ConfigureAwait( false );

            OwnedOverlay.RequireNoGrim( options.Output );
            await Receipt
                .Write( proof, options, facts )
                .ConfigureAwait( false );

            Console.WriteLine( $"{proof.Group} {proof.Name} passed; evidence in {options.Output}" );

            return 0;
        }
        catch ( ArgumentException error )
        {
            Console.Error.WriteLine( "smproof: " + error.Message );

            return 2;
        }
        catch ( Exception error ) when ( error is ProofFailure or Tmds.DBus.Protocol.DBusErrorReplyException )
        {
            Console.Error.WriteLine( "smproof: proof failed: " + error.Message );

            return 1;
        }
        catch ( OperationCanceledException error )
        {
            Console.Error.WriteLine( "smproof: " + error.Message );

            return SignalBudget.InterruptedExitCode;
        }
        catch ( HarnessCleanupException error )
        {
            // The original failure and the failed cleanup are both in the message; an interrupted run keeps its signal status.
            Console.Error.WriteLine( "smproof: " + error.Message );

            return error.Original is OperationCanceledException ? SignalBudget.InterruptedExitCode : 1;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            // A harness that cannot run, such as a compositor that exits at start, is a failed run, not a crash: unhandled, it aborted
            // the runtime and left a core dump and a desktop crash notification for every attempt. The whole exception keeps the stack.
            Console.Error.WriteLine( "smproof: harness failed: " + error );

            return 1;
        }
    }

    /// <summary>The checkout holding this tool, found from the working directory so a build from any checkout proves that checkout.</summary>
    private static string Root( )
    {
        for ( var directory = new DirectoryInfo( Environment.CurrentDirectory ); directory is not null; directory = directory.Parent )
        {
            if ( File.Exists( Path.Combine( directory.FullName, LocalNames.SharpMarkerSlnx ) ) )
            {
                return directory.FullName;
            }
        }

        throw new ArgumentException( "Run smproof from inside a Wayscriber checkout." );
    }
}

file static class LocalNames
{
    internal const string H = "-h";

    internal const string Help = "--help";

    internal const string List = "list";

    internal const string P0Keyboard = "--p0-keyboard";

    internal const string P0SessionLock = "--p0-session-lock";

    internal const string P1Monitors = "--p1-monitors";

    internal const string SharpMarkerSlnx = "SharpMarker.slnx";
}
