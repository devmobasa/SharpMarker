using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

public sealed class RecordingDiscardConsentTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-take-consent" ).FullName;

    [Theory]
    [InlineData( "take.mp4", "only video" )]
    [InlineData( "take.mkv.ts", "timestamp only" )]
    [InlineData( "portal-token", "no video" )]
    [InlineData( "take.mkv", "" )]
    public async Task DiscardPreservesFoldersAbsentFromTheDescribedCondition( string name, string contents )
    {
        var described = Directory.CreateDirectory( Path.Combine( _root, "described" ) ).FullName;
        File.WriteAllText( Path.Combine( described, "take.mkv" ), "recorded video" );
        var undescribed = Directory.CreateDirectory( Path.Combine( _root, "undescribed" ) ).FullName;
        var kept = Path.Combine( undescribed, name );
        File.WriteAllText( kept, contents );
        var recorder = new ScreenRecording( _root, new ProcessRunner( ) );
        var shown = recorder.InspectUnfinished( )!;
        Assert.Equal( 1, shown.Count );

        var deleted = await recorder.DiscardAsync( shown.Condition, TestContext.Current.CancellationToken );

        Assert.True( deleted );
        Assert.False( Directory.Exists( described ) );
        Assert.True( File.Exists( kept ) );
        Assert.Equal( contents, File.ReadAllText( kept ) );
    }

    [Fact]
    public async Task ANewTakeAfterConfirmationPreventsDeletingAnyTake( )
    {
        var first = Directory.CreateDirectory( Path.Combine( _root, "first" ) ).FullName;
        File.WriteAllText( Path.Combine( first, "take.mkv" ), "first" );
        var recorder = new ScreenRecording( _root, new ProcessRunner( ) );
        var shown = recorder.InspectUnfinished( )!;

        var later = Directory.CreateDirectory( Path.Combine( _root, "later" ) ).FullName;
        File.WriteAllText( Path.Combine( later, "take.mkv" ), "later" );
        var deleted = await recorder.DiscardAsync( shown.Condition, TestContext.Current.CancellationToken );

        Assert.False( deleted );
        Assert.Equal( 2, RecordingTake.ReadUnfinished( _root ).Length );

        deleted = await recorder.DiscardAsync( recorder.InspectUnfinished( )!.Condition, TestContext.Current.CancellationToken );

        Assert.True( deleted );
        Assert.Empty( RecordingTake.ReadUnfinished( _root ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
