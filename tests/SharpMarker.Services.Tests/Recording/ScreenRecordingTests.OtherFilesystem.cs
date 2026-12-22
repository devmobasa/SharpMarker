using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Takes lie in the state folder and recordings are saved in the screenshot folder, which may be another disk, a network share or only
/// another btrfs subvolume. No rename reaches there, so the file is copied. A recording could once not be saved there at all.
/// </summary>
public sealed partial class ScreenRecordingTests
{
    private const string SharedMemory = "/dev/shm";

    private const int CrossDeviceError = 18;

    /// <summary>The real operations, with every folder on a filesystem of its own.</summary>
    private static FileOperations ApartFolders => FileOperations.Durable with
    {
        Move = ( source, destination, replace ) =>
        {
            if ( Path.GetDirectoryName( source ) != Path.GetDirectoryName( destination ) )
            {
                throw new IOException( "Invalid cross-device link", CrossDeviceError );
            }

            FileOperations.Durable.Move( source, destination, replace );
        }
    };

    [Theory]
    [InlineData( true, ".mp4" )]
    [InlineData( false, ".mkv" )]
    [Trait( "Category", "Linux" )]
    public async Task ATakeIsCopiedToAScreenshotFolderOnAnotherFilesystem( bool muxed, string extension )
    {
        LeaveTake( "one" );
        var recording = Saving( ApartFolders, muxed ? Script( CopyingMuxer ) : NoMuxer );

        var saved = await recording.RecoverAsync( Capture, TestContext.Current.CancellationToken );

        Assert.Equal( extension, Path.GetExtension( saved.Path ) );
        Assert.Equal( saved.Path, Assert.Single( Directory.GetFileSystemEntries( Saved ) ) );
        Assert.Equal( "one", File.ReadAllText( saved.Path! ) );
        Assert.Equal( $"Saved {Path.GetFileName( saved.Path )}", saved.Notice.Format( UiText.English ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>The same with a real second filesystem, where the machine has one, so that the kernel's own error is recognised.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeOnARealOtherFilesystemIsSaved( )
    {
        Assert.SkipUnless( Directory.Exists( SharedMemory ), "This system has no /dev/shm." );
        var other = Path.Combine( SharedMemory, "wayscriber-recording-" + Guid.NewGuid( ) );
        try
        {
            LeaveTake( "one", other );
            Assert.SkipUnless( IsApart( Path.Combine( other, "one", "take.mkv" ) ), "/dev/shm is on the filesystem of the temporary folder." );
            var recording = Saving( FileOperations.Durable, NoMuxer, other );

            var saved = await recording.RecoverAsync( Capture, TestContext.Current.CancellationToken );

            Assert.Equal( "one", File.ReadAllText( saved.Path! ) );
            Assert.Empty( Directory.GetDirectories( other ) );
        }
        finally
        {
            Directory.Delete( other, recursive: true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task CancellingTheCopyKeepsTheTakeAndLeavesNoPartOfAFile( )
    {
        LeaveTake( "one" );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var files = ApartFolders with
        {
            WriteNewFile = ( path, write ) => FileOperations.Durable.WriteNewFile( path, stream =>
            {
                cancel.Cancel( );
                write( stream );
            } )
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => Saving( files, NoMuxer ).RecoverAsync( Capture, cancel.Token ) );

        Assert.Empty( Directory.GetFileSystemEntries( Saved ) );
        Assert.Equal( "one", File.ReadAllText( Path.Combine( Root, "one", "take.mkv" ) ) );
    }

    /// <summary>A copy of a Matroska take leaves the original, which stays while the copy is not confirmed on disk.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ACopyWhoseFolderFlushFailedKeepsTheTakeToOfferAgain( )
    {
        LeaveTake( "one" );
        var files = ApartFolders with { FlushDirectory = Unflushed.FlushDirectory };
        var recording = Saving( files, NoMuxer );

        var saved = await recording.RecoverAsync( Capture, TestContext.Current.CancellationToken );

        Assert.Equal( "one", File.ReadAllText( saved.Path! ) );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.RecordingSavedUnconfirmedCopyKept ), saved.Notice );
        Assert.Single( await recording.FindUnfinishedAsync( TestContext.Current.CancellationToken ) );
    }

    /// <summary>The first copy runs out of space. It leaves nothing behind, its take stays, and the other take is saved all the same.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeThatCannotBeSavedDoesNotKeepTheOthersFromBeingSaved( )
    {
        LeaveTake( "one" );
        LeaveTake( "two" );
        var copies = 0;
        var files = ApartFolders with
        {
            WriteNewFile = ( path, write ) => FileOperations.Durable.WriteNewFile( path, stream =>
            {
                write( stream );
                if ( ++copies == 1 )
                {
                    throw new IOException( "No space left on device" );
                }
            } )
        };

        var failure = await Assert.ThrowsAsync<IOException>( ( ) =>
            Saving( files, NoMuxer ).RecoverAsync( Capture, TestContext.Current.CancellationToken ) );

        Assert.Equal( "No space left on device", failure.Message );
        var saved = File.ReadAllText( Assert.Single( Directory.GetFileSystemEntries( Saved ) ) );
        var kept = File.ReadAllText( Path.Combine( Assert.Single( Directory.GetDirectories( Root ) ), "take.mkv" ) );
        Assert.Equal( ["one", "two"], new[] { saved, kept }.Order( ) );
    }

    /// <summary>Leaves a take as a crash does: a folder holding the recorder's video, whose content is its own name.</summary>
    private void LeaveTake( string name, string? root = null )
    {
        var folder = Directory.CreateDirectory( Path.Combine( root ?? Root, name ) ).FullName;
        File.WriteAllText( Path.Combine( folder, "take.mkv" ), name );
    }

    private bool IsApart( string source )
    {
        try
        {
            var probe = Path.Combine( _folder, "probe" );
            FileOperations.Durable.Move( source, probe, false );
            FileOperations.Durable.Move( probe, source, false );

            return false;
        }
        catch ( IOException error ) when ( error.HResult == CrossDeviceError )
        {
            return true;
        }
    }

    private ScreenRecording Saving( FileOperations files, string muxer, string? root = null )
    {
        var recording = new ScreenRecording( root ?? Root, new ProcessRunner( ), "/nonexistent/recorder", muxer, new CaptureFileSaver( files ) );
        _recordings.Add( recording );

        return recording;
    }
}
