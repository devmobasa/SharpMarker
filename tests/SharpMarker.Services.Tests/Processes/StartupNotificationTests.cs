using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Collection( ReceivedCommandSocketCollection.Name )]
[Trait( "Category", "Linux" )]
public sealed class StartupNotificationTests
{
    [Fact]
    public async Task RestoreFailureIsVisibleWithoutInterpretingTheFilenameAsMarkup( )
    {
        // The helper records its arguments before it exits. Its standard output is read only for a short while after the exit, which a
        // busy test process can miss.
        using var helper = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.arguments\"" );
        var result = await StartupFailureNotification.ShowAsync( "Wayscriber could not start",
            "Cannot restore session '<notes>.wayscriber'. Repair it or move it aside.",
            TestContext.Current.CancellationToken, helper.Path );

        Assert.True( result.Success, $"{result.Failure}: {result.Error}" );
        var arguments = await File.ReadAllTextAsync( helper.Path + ".arguments", TestContext.Current.CancellationToken );
        Assert.Contains( "Wayscriber could not start", arguments );
        Assert.Contains( "&lt;notes&gt;.wayscriber", arguments );
        Assert.Contains( "move it aside", arguments );
    }
}
