using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CompanionCommandTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CompanionGetsOneCompleteProfileTargetAndOwnerBuild( bool about )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var code = directory.File( "companion" );
        Directory.CreateDirectory( code );
        var filename = ConfiguratorProfileNames.BundledExecutable + (OperatingSystem.IsWindows( ) ? ".exe" : "");
        File.WriteAllText( Path.Combine( code, filename ), "stand-in; never executed" );
        HelperCommand? launched = null;
        var copied = "";
        var companion = new PreviewCompanion( directory.Root, code, ( command, _, _ ) =>
        {
            launched = command;

            return Task.FromResult( new CompanionResult( null, "build details" ) );
        }, ( text, _ ) =>
        {
            copied = text;

            return Task.CompletedTask;
        } );

        var request = Request( about );
        using var result = await companion.RunAsync( request, "en", CancellationToken.None );

        Assert.NotNull( launched );
        Assert.Equal( Path.Combine( code, filename ), launched.Executable );
        Assert.Equal( new[] { "--profile", directory.Root, "--owner-pipe" }, launched.Arguments.Take( 3 ) );
        Assert.Equal( new[] { "--ui-language", "en" }, launched.Arguments.TakeLast( 2 ) );
        Assert.DoesNotContain( "--config", launched.Arguments );
        if ( about )
        {
            Assert.Equal( "--about", launched.Arguments[3] );
            Assert.Equal( "--app-build", launched.Arguments[4] );
            Assert.False( string.IsNullOrEmpty( launched.Arguments[5] ) );
            Assert.Equal( "build details", copied );
        }
        else
        {
            Assert.Equal( new[] { "--section", "overlay", "--field", "overlay.onboardingHints" }, launched.Arguments.Skip( 3 ).Take( 4 ) );
            Assert.Empty( copied );
        }
    }

    [Fact]
    public async Task MissingCompanionFailsWithoutStartingAProcess( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var called = false;
        var companion = new PreviewCompanion( directory.Root, directory.Root, ( _, _, _ ) =>
        {
            called = true;

            return Task.FromResult( new CompanionResult( null ) );
        } );

        using var result = await companion.RunAsync( new LaunchAbout( default ), "en", CancellationToken.None );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.AboutCompanionMissing ), result.Failure?.Feedback );
        Assert.False( called );
    }

    private static OperationRequest Request( bool about )
    {
        if ( about )
        {
            return new LaunchAbout( default );
        }

        return new LaunchConfigurator( default, "overlay", ConfiguratorFieldTarget.Parse( "overlay.onboardingHints" ) );
    }
}
