namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProfileQueueTests
{
    [Fact]
    public async Task ReadsAndWritesStayOrderedAndAFailedReadDoesNotPoisonReload( )
    {
        List<string> reports = [];
        var queue = new PreviewSettingsQueue( ( notice, _ ) => reports.Add( notice( UiText.English ) ) );
        using var release = new ManualResetEventSlim( );
        var failed = queue.Read<int>( ( ) => throw new IOException( "Unreadable profile" ) );
        await Assert.ThrowsAsync<IOException>( ( ) => failed );
        await queue.Saved;

        var value = 0;
        queue.Save( HostSetting.Toolbar, ( ) =>
        {
            release.Wait( );
            value = 1;
        } );
        var read = queue.Read( ( ) => value );
        Assert.False( read.IsCompleted );
        release.Set( );
        Assert.Equal( 1, await read );

        var broken = queue.Read<int>( ( ) => throw new IOException( "Second read failed" ) );
        await Assert.ThrowsAsync<IOException>( ( ) => broken );
        Assert.Equal( 1, await queue.Read( ( ) => value ) );
        Assert.Contains( "Second read failed", reports );
    }
}
