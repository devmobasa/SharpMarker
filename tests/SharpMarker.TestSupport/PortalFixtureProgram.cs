namespace SharpMarker.TestSupport;

internal static class PortalFixtureProgram
{
    private static async Task<int> Main( string[] args )
    {
        if ( args.Length != 4 || args[0] != "--file-chooser" )
        {
            return 2;
        }

        await using var portal = await FakePortal.StartAsync( args[1], new( FakeMode.RespondBeforeReply, 0, args[2] ) );
        await File.WriteAllTextAsync( args[3] + ".ready", "ready" );
        var call = await portal.Call;
        await File.WriteAllTextAsync( args[3] + ".called", call.Handle );
        await Task.Delay( Timeout.InfiniteTimeSpan );

        return 0;
    }
}
