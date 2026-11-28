using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class PickerProtocolTests
{
    [Fact]
    public void APathContainingQuotesNewlinesAndUnicodeRemainsOneProtocolLine( )
    {
        var selected = new PngPickerMessage.Selected( "/tmp/é \"quoted\"\nimage.png", "é image" );
        var line = PngPickerProtocol.Write( selected );
        Assert.DoesNotContain( '\n', line );
        Assert.Equal( selected, PngPickerProtocol.Read( line ) );
    }

    [Fact]
    public void AClipboardHandoffKeepsItsLinesAsOneProtocolLine( )
    {
        var handoff = new PngPickerMessage.ClipboardHandoff( "Wayscriber\nVersion: 0.1.0\nCommit: unavailable" );
        var line = PngPickerProtocol.Write( handoff );

        Assert.DoesNotContain( '\n', line );
        Assert.Equal( handoff, PngPickerProtocol.Read( line ) );
        Assert.Null( PngPickerProtocol.Read( "{\"event\":\"clipboard\",\"text\":\"\"}" ) );
    }

    [Theory]
    [InlineData( "GTK debug" )]
    [InlineData( "{broken" )]
    [InlineData( "[]" )]
    [InlineData( "{\"event\":\"selected\",\"path\":\"relative.png\",\"name\":\"image\"}" )]
    public void NonAnswersNeverBecomeSelections( string line ) => Assert.Null( PngPickerProtocol.Read( line ) );

    [Fact]
    public async Task TheParentsLivenessPipeEndsOnEof( )
    {
        using var pipe = new MemoryStream( new byte[] { 1, 2 } );
        await PngPickerProtocol.WaitForEndOfInputAsync( pipe, TestContext.Current.CancellationToken );
        Assert.Equal( pipe.Length, pipe.Position );
    }
}
