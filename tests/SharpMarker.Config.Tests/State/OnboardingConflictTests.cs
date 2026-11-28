using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Tour progress is written over a file that holds what this store last wrote, as after a write whose publication was not confirmed,
/// and never over an edit from outside. Every save after one unconfirmed write once conflicted until restart.
/// </summary>
public sealed class OnboardingConflictTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-onboarding-conflict-" ).FullName;

    private string File => Path.Combine( _root, "state", "onboarding.json" );

    [Fact]
    public void ASaveAfterOneWhoseFlushFailedWritesAgain( )
    {
        var failFlush = false;
        var files = FileOperations.Durable with { FlushDirectory = directory => Flush( directory, ref failFlush ) };
        var store = new OnboardingStore( File, files );
        store.Load( existingProfile: false );

        failFlush = true;
        Assert.Equal( SettingsError.Io, store.Save( new( ) { Step = 1 } )
            .Error );

        Assert.True( store.Save( new( ) { Step = 2 } )
            .Success );
        Assert.Equal( 2, new OnboardingStore( File ).Load( existingProfile: true )
            .Step );
    }

    [Fact]
    public void AnEditFromOutsideIsNotWrittenOver( )
    {
        var store = new OnboardingStore( File );
        store.Load( existingProfile: false );
        var outside = new OnboardingStore( File );
        outside.Load( existingProfile: false );
        Assert.True( outside.Save( OnboardingDocument.Seen )
            .Success );

        Assert.Equal( SettingsError.Conflict, store.Save( new( ) { Step = 3 } )
            .Error );
        Assert.Equal( TourProgress.Completed, new OnboardingStore( File ).Load( existingProfile: false )
            .Tour );
    }

    /// <summary>Flushes <paramref name="directory"/>, or fails once after the rename, as a full disk can, when <paramref name="fail"/> asks.</summary>
    private static void Flush( string directory, ref bool fail )
    {
        if ( fail )
        {
            fail = false;

            throw new IOException( "Flush failed" );
        }

        FileOperations.Durable.FlushDirectory( directory );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
