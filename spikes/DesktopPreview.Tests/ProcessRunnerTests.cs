using System.Text;
using SharpMarker.Config;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProcessRunnerTests
{
    private const int DeadlineSeconds = 3;

    private const int OutputBytes = 123;

    [Fact]
    public async Task AboutUsesThePortableRunnerAndKeepsItsReadyProtocol( )
    {
        var ready = PngPickerProtocol.Write( new PngPickerMessage.Ready( ) ) + "\n";
        var inner = new CapturingRunner { Output = Encoding.UTF8.GetBytes( ready ) };
        var runner = new ConfiguratorRunner( CompanionKind.About, runner: new PreviewProcessRunner( inner ) );

        var result = await runner.RunAsync( new HelperCommand( "fixture", [] ), TestContext.Current.CancellationToken );

        Assert.Null( result.Failure );
        Assert.NotNull( inner.Limits );
        Assert.True( inner.Limits.HoldInputOpen );
        Assert.Equal( Timeout.InfiniteTimeSpan, inner.Limits.Deadline );
    }

    [Fact]
    public async Task MacHelpersKeepTheirCancellationBudgetWithoutRequiringAnUnsupportedParentExitKill( )
    {
        var inner = new CapturingRunner( );
        var runner = new PreviewProcessRunner( inner );
        using var canceled = new CancellationTokenSource( );
        var limits = new ProcessLimits( TimeSpan.FromSeconds( DeadlineSeconds ), OutputBytes: OutputBytes );

        await runner.RunAsync( "fixture", [], limits, cancellationToken: canceled.Token );

        Assert.Equal( limits.Deadline, inner.Limits?.Deadline );
        Assert.Equal( limits.OutputBytes, inner.Limits?.OutputBytes );
        Assert.Equal( canceled.Token, inner.Stop );
        var expected = OperatingSystem.IsMacOS( ) ? ChildLifetime.SurviveParent : ChildLifetime.Owned;
        Assert.Equal( expected, inner.Limits?.Lifetime );
    }

    private sealed class CapturingRunner : IProcessRunner
    {
        internal byte[] Output { get; init; } = [];

        internal ProcessLimits? Limits { get; private set; }

        internal CancellationToken Stop { get; private set; }

        public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits,
            ReadOnlyMemory<byte>? input = null, CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
        {
            Limits = limits;
            Stop = cancellationToken;

            return Task.FromResult( new ProcessResult( 0, Output, "" ) );
        }
    }
}
