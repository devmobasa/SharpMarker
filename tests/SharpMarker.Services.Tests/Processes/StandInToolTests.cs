using System.ComponentModel;
using System.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Stand-in tools start reliably while other tests start processes in parallel.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class StandInToolTests
{
    private const int Writers = 8;

    private const int StandInsPerWriter = 80;

    [Fact]
    public async Task StandInsStartWhileOtherThreadsStartProcesses( )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            Assert.Skip( "Stand-in tools are POSIX shell scripts." );
        }

        using var stop = new CancellationTokenSource( );

        // Children that other tests start inherit this process's descriptors until they exec.
        var others = Enumerable
            .Range( 0, 4 )
            .Select( _ => Task.Run( ( ) =>
            {
                while ( !stop.IsCancellationRequested )
                {
                    using var child = Process.Start( new ProcessStartInfo( "/bin/true" ) { UseShellExecute = false } ) ??
                                      throw new InvalidOperationException( "/bin/true did not start." );

                    child.WaitForExit( );
                }
            } ) )
            .ToArray( );

        try
        {
            var failures = (await Task.WhenAll( Enumerable
                    .Range( 0, Writers )
                    .Select( _ => Task.Run( StartStandIns ) ) ))
                .SelectMany( failed => failed )
                .ToList( );

            Assert.True( failures.Count == 0,
                $"{failures.Count} of {Writers * StandInsPerWriter} stand-ins did not start; the first: {failures.FirstOrDefault( )}" );
        }
        finally
        {
            await stop.CancelAsync( );
            await Task.WhenAll( others );
        }
    }

    private static List<string> StartStandIns( )
    {
        var failures = new List<string>( );
        for ( var index = 0; index < StandInsPerWriter; index++ )
        {
            using var tool = new StandInTool( "exit 0\n" );
            try
            {
                using var run = Process.Start( new ProcessStartInfo( tool.Path ) { UseShellExecute = false } ) ??
                                throw new InvalidOperationException( "The stand-in did not start." );

                run.WaitForExit( );
            }
            catch ( Win32Exception ex )
            {
                failures.Add( $"error {ex.NativeErrorCode}, {ex.Message}" );
            }
        }

        return failures;
    }
}
