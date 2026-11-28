using System.Diagnostics;
using System.Globalization;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class RecordedToolTests
{
    private const int InvocationCount = 2;

    private const int PollMilliseconds = 10;

    [Fact( Timeout = 10_000 )]
    public async Task NotificationFilesStayUntilEveryWriterHasExited( )
    {
        var tool = new RecordedTool( InvocationCount,
            "while [ ! -e \"$0.release.$$\" ]; do sleep 0.01; done\nprintf '%s\\n' \"$$\" >> \"$0.completed\"\n" );
        var folder = tool.Tool.Folder;
        using var first = Start( tool );
        using var second = Start( tool );
        try
        {
            while ( tool.Invocations( ).Length < InvocationCount )
            {
                await Task.Delay( PollMilliseconds, TestContext.Current.CancellationToken );
            }

            var firstRecorded = int.Parse( tool.Invocations( )[0], CultureInfo.InvariantCulture );
            var leading = first.Id == firstRecorded ? first : second;
            var remaining = leading == first ? second : first;

            var disposal = tool.DisposeAsync( ).AsTask( );
            Assert.False( disposal.IsCompleted, "Cleanup returned while both notification writers were held." );
            Assert.True( Directory.Exists( folder ) );
            File.WriteAllText( tool.Tool.Path + ".release." + leading.Id, "release" );
            await leading.WaitForExitAsync( TestContext.Current.CancellationToken );

            Assert.False( disposal.IsCompleted, "Cleanup joined only the first notification." );
            File.WriteAllText( tool.Tool.Path + ".release." + remaining.Id, "release" );
            await disposal;

            Assert.True( remaining.HasExited );
            Assert.False( Directory.Exists( folder ) );
        }
        finally
        {
            await Stop( first );
            await Stop( second );
            if ( Directory.Exists( folder ) )
            {
                tool.Tool.Dispose( );
            }
        }
    }

    private static Process Start( RecordedTool tool ) => Process.Start( new ProcessStartInfo( tool.Tool.Path ) { UseShellExecute = false } )!;

    private static async Task Stop( Process child )
    {
        if ( !child.HasExited )
        {
            child.Kill( entireProcessTree: true );
        }

        await child.WaitForExitAsync( CancellationToken.None );
    }
}
