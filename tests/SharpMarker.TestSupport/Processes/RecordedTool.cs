using System.Diagnostics;
using System.Globalization;
using SharpMarker.Foundation;

namespace SharpMarker.TestSupport;

/// <summary>Records each helper process so its caller can join every invocation before deleting its files.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( OsPlatformNames.Linux )]
internal sealed class RecordedTool : IAsyncDisposable
{
    private const string InvocationSuffix = ".invocations";

    private const string RecordProcess = "printf '%s\\n' \"$$\" >> \"$0.invocations\"\n";

    private const int PollMilliseconds = 10;

    private static readonly TimeSpan CleanupTimeout = TimeSpan.FromSeconds( 10 );

    private readonly int _expectedInvocations;

    public RecordedTool( int expectedInvocations, string body )
    {
        _expectedInvocations = expectedInvocations;
        Tool = new( RecordProcess + body );
    }

    public StandInTool Tool { get; }

    private async Task WaitForExitsAsync( int count, CancellationToken stop )
    {
        string[] recorded;
        do
        {
            stop.ThrowIfCancellationRequested( );
            recorded = Invocations( );
            if ( recorded.Length < count )
            {
                await Task.Delay( PollMilliseconds, stop );
            }
        }
        while ( recorded.Length < count );

        Assert.Equal( count, recorded.Length );
        foreach ( var entry in recorded )
        {
            Process process;
            try
            {
                process = Process.GetProcessById( int.Parse( entry, CultureInfo.InvariantCulture ) );
            }
            catch ( ArgumentException )
            {
                // The parent already reaped this invocation.
                continue;
            }

            using ( process )
            {
                await process.WaitForExitAsync( stop );
            }
        }
    }

    public string[] Invocations( ) => File.Exists( Tool.Path + InvocationSuffix ) ? File.ReadAllLines( Tool.Path + InvocationSuffix ) : [];

    public async ValueTask DisposeAsync( )
    {
        using var cleanup = new CancellationTokenSource( CleanupTimeout );
        await WaitForExitsAsync( _expectedInvocations, cleanup.Token );

        Tool.Dispose( );
    }
}
