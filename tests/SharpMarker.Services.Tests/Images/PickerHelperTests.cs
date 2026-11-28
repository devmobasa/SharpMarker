using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class PickerHelperTests
{
    [Fact]
    public async Task FragmentedReadyAndUtf8SelectionSurviveNoisyOutput( )
    {
        using var tool = new StandInTool(
            "printf 'noise\\n{\"event\":\"rea'\nprintf 'dy\"}\\n'\nprintf '{\"event\":\"selected\",\"path\":\"/tmp/é image.png\",\"name\":\"é\"}\\n'\n" );

        var result = await new PickerHelper( ).PickAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );
        Assert.Equal( "/tmp/é image.png", Assert.IsType<FileChooserOutcome.Selected>( result )
            .Path );
    }

    [Theory]
    [InlineData( "printf '{\"event\":\"selected\",\"path\":\"/tmp/image.png\"}\\n'\n" )]
    [InlineData( "printf '{\"event\":\"ready\"}\\n{\"event\":\"selected\",\"path\":\"relative.png\"}\\n'\n" )]
    [InlineData( "head -c 17000 /dev/zero\n" )]
    public async Task InvalidOrOversizedAnswersCannotSelectAFile( string body )
    {
        using var tool = new StandInTool( body );
        Assert.IsType<FileChooserOutcome.Failed>( await new PickerHelper( ).PickAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public async Task CancelReapsAHelperWaitingForItsParent( )
    {
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\nread line\n" );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        stop.CancelAfter( TimeSpan.FromMilliseconds( 250 ) );
        Assert.IsType<FileChooserOutcome.Cancelled>( await new PickerHelper( ).PickAsync( new( tool.Path, [] ), stop.Token ) );
    }
}
