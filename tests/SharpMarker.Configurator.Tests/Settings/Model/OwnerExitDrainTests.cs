using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>An exiting owner waits for the save being written and for nothing once it is done or when none runs.</summary>
public sealed class OwnerExitDrainTests
{
    [Fact]
    public void TheOwnerWaitsForTheSaveBeingWrittenOnly( )
    {
        var drain = new OwnerExitDrain( );
        Assert.True( drain.ActiveSave.IsCompletedSuccessfully );

        var completion = drain.SaveStarted( );
        drain.BeginExit( );
        var waiting = drain.ActiveSave;
        Assert.True( drain.Exiting );
        Assert.False( waiting.IsCompleted );

        drain.SaveFinished( completion );
        Assert.True( completion.Task.IsCompletedSuccessfully );
        Assert.True( drain.ActiveSave.IsCompletedSuccessfully );
    }
}
