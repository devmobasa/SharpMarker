using System.Diagnostics;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

public static partial class MacPreviewSmokeCheck
{
    private static async Task<bool> RunPhase( string executable, string root, string evidence, string phase, bool software,
        List<MacSmokeEvent> events, List<string> backends, CancellationToken stop )
    {
        var received = new List<MacSmokeEvent>( );
        var start = CreateStart( executable, root, phase, software );
        var result = await RunChild( start, evidence, phase, line => ReceiveEvent( line, phase, root, received ), stop )
            .ConfigureAwait( false );
        var backend = result.Output
            .Split( '\n' )
            .FirstOrDefault( line => line.StartsWith( MacPreviewProtocol.BackendPrefix, StringComparison.Ordinal ) );
        backend = backend?[MacPreviewProtocol.BackendPrefix.Length..].Trim( );
        backends.Add( backend ?? "unknown" );
        var correctOrder = received
            .Select( item => item.Step )
            .SequenceEqual( MacSmokeProtocol.PhaseSteps( phase ) );
        var ready = result.Output.Contains( MacPreviewProtocol.StartupReady, StringComparison.Ordinal );
        var correctBackend = backend is "Metal" or "OpenGL" or "Software" && (!software || backend == "Software");
        var expectedExit = phase == MacSmokeProtocol.Checkpoint ? result.Forced : result.ExitCode == 0 && !result.Forced;
        var passed = correctOrder && ready && correctBackend && expectedExit && string.IsNullOrWhiteSpace( result.Error );
        if ( !passed )
        {
            var reason = $"Native phase {phase} failed: exit={result.ExitCode}, forced={result.Forced}, ready={ready}, backend={backend}; see process logs.";
            received = received
                .Select( item => item with { Status = MacSmokeProtocol.Fail, Reason = reason } )
                .ToList( );
        }

        events.AddRange( received );

        return passed;
    }

    private static bool ReceiveEvent( string line, string phase, string root, List<MacSmokeEvent> received )
    {
        if ( !line.StartsWith( '{' ) )
        {
            return false;
        }

        var item = MacSmokeProtocol.Decode( line );
        item = MacSmokeArtifacts.Validate( item, Path.Combine( root, ArtifactDirectory ) );
        received.Add( item );

        return phase == MacSmokeProtocol.Checkpoint && item is { Step: MacSmokeProtocol.RecoveryReady, Status: MacSmokeProtocol.Pass };
    }

    private static async Task<MacSmokeEvent> RunSettings( string executable, string root, string evidence, CancellationToken stop )
    {
        var companion = Path.Combine( Path.GetDirectoryName( executable )!, ConfiguratorProfileNames.CompanionDirectory,
            ConfiguratorProfileNames.BundledExecutable );
        var start = IsolatedStart( companion, root );
        start.ArgumentList.Add( ConfiguratorProfileNames.Argument );
        start.ArgumentList.Add( Path.Combine( root, ProfileDirectory ) );
        start.ArgumentList.Add( ConfiguratorProfileNames.OwnerPipeArgument );
        var ready = false;
        var result = await RunChild( start, evidence, MacSmokeProtocol.Settings, line =>
        {
            if ( PngPickerProtocol.Read( line ) is PngPickerMessage.Ready )
            {
                ready = true;
            }

            return ready;
        }, stop, closeInput: true )
            .ConfigureAwait( false );
        var passed = ready && result.ExitCode == MacSmokeProtocol.OwnerEndedExitCode && !result.Forced && string.IsNullOrWhiteSpace( result.Error );

        var reason = "Companion failed readiness or clean shutdown; see settings logs.";
        if ( passed )
        {
            reason = "Companion reported ready with --profile, then closed on owner-pipe EOF.";
        }

        return new( MacSmokeProtocol.Settings, passed ? MacSmokeProtocol.Pass : MacSmokeProtocol.Fail, reason );
    }

    private static async Task<ChildResult> RunChild( ProcessStartInfo start, string evidence, string name, Func<string, bool> ready,
        CancellationToken stop, bool closeInput = false )
    {
        var stdout = new StringBuilder( );
        var errors = Task.FromResult( string.Empty );
        var forced = false;
        using var child = new Process { StartInfo = start };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( TimeSpan.FromSeconds( MacSmokeProtocol.TimeoutSeconds ) );
        try
        {
            stop.ThrowIfCancellationRequested( );
            child.Start( );
            errors = child.StandardError.ReadToEndAsync( );
            var signaled = false;
            try
            {
                while ( true )
                {
                    var line = await child.StandardOutput.ReadLineAsync( deadline.Token )
                        .ConfigureAwait( false );
                    if ( line is null )
                    {
                        break;
                    }

                    stdout.AppendLine( line );
                    var received = ready( line );
                    if ( !received || signaled )
                    {
                        continue;
                    }

                    signaled = true;
                    if ( closeInput )
                    {
                        child.StandardInput.Close( );
                    }
                    else
                    {
                        child.Kill( entireProcessTree: true );
                        forced = true;
                    }
                }

                await child.WaitForExitAsync( deadline.Token )
                    .ConfigureAwait( false );
            }
            finally
            {
                if ( !child.HasExited )
                {
                    child.Kill( entireProcessTree: true );
                    forced = true;
                }

                await child.WaitForExitAsync( )
                    .ConfigureAwait( false );
            }

            var error = await errors.ConfigureAwait( false );
            await WriteProcessLogs( evidence, name, stdout.ToString( ), error )
                .ConfigureAwait( false );

            return new( child.ExitCode, forced, stdout.ToString( ), error );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            var childErrors = await errors.ConfigureAwait( false );
            await WriteProcessLogs( evidence, name, stdout.ToString( ), childErrors + error )
                .ConfigureAwait( false );

            return new( -1, forced, stdout.ToString( ), error.Message );
        }
    }

    private static async Task WriteProcessLogs( string directory, string name, string stdout, string stderr )
    {
        await File.WriteAllTextAsync( Path.Combine( directory, name + StdoutSuffix ), stdout )
            .ConfigureAwait( false );
        await File.WriteAllTextAsync( Path.Combine( directory, name + StderrSuffix ), stderr )
            .ConfigureAwait( false );
    }

    private sealed record ChildResult( int ExitCode, bool Forced, string Output, string Error );

    private const string StdoutSuffix = ".stdout.log";

    private const string StderrSuffix = ".stderr.log";
}
