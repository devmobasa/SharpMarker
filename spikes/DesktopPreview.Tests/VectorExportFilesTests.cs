using System.Text;
using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class VectorExportFilesTests
{
    [Fact]
    public void SingleFileUsesTheChosenPathAndReplacesOnlyAfterWriting( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Chosen.pdf" );
        File.WriteAllText( path, "old" );

        var files = FileOperations.Durable with
        {
            Move = ( temporary, target, replace ) =>
            {
                Assert.Equal( "old", File.ReadAllText( target ) );
                Assert.Equal( "new", File.ReadAllText( temporary ) );
                Assert.True( replace );
                File.Move( temporary, target, replace );
            }
        };

        var saved = new PreviewVectorFiles( files ).Save( Chosen( path ), [Bytes( "new" )], false, CancellationToken.None );

        Assert.Equal( [path], saved );
        Assert.Equal( "new", File.ReadAllText( path ) );
        Assert.Single( Directory.GetFiles( directory.Root ) );
    }

    /// <summary>
    /// A chosen name that was free when the save started is published without replacing, so a file another program puts there meanwhile
    /// stays as it is; the save fails and its staged file is removed.
    /// </summary>
    [Fact]
    public void AChosenFileThatAppearsDuringTheSaveStaysAndTheStagedFileIsRemoved( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Chosen.pdf" );
        var files = FileOperations.Durable with
        {
            Move = ( temporary, target, replace ) =>
            {
                Assert.False( replace );
                File.WriteAllText( target, "theirs" );
                File.Move( temporary, target, replace );
            }
        };

        Assert.Throws<PreviewNameTakenException>( ( ) => new PreviewVectorFiles( files ).Save( Chosen( path ), [Bytes( "new" )], false,
            CancellationToken.None ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
        Assert.Equal( "theirs", File.ReadAllText( path ) );
    }

    /// <summary>
    /// A name that was free when the save dialog returned and that another program takes while the export is rendered is not taken as
    /// consent to replace: that file stays, nothing is written, and the save fails asking for another name. PNG exports publish the same way.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFreeNameAnotherFileTakesAfterTheDialogStaysAndTheSaveAsksForAnotherName( bool png )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( png ? "Chosen.png" : "Chosen.pdf" );
        var chosen = Chosen( path );
        File.WriteAllText( path, TheirPage );

        var exporter = png ? new PreviewVectorFiles( PreviewDrawingFiles.PngFiles ) : new PreviewVectorFiles( );
        var error = Assert.Throws<PreviewNameTakenException>( ( ) => exporter.Save( chosen, [Bytes( "new" )], false, CancellationToken.None ) );

        Assert.Contains( "choose another name", error.Message, StringComparison.Ordinal );
        Assert.Equal( TheirPage, File.ReadAllText( path ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>
    /// The replacement the save dialog approved covers the file it asked about. One that another program swaps in or rewrites before the save
    /// stays as it is, nothing is written, and the save asks for another name.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnApprovedFileThatAnotherProgramChangesStaysAndTheSaveAsksForAnotherName( bool swapped )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Chosen.pdf" );
        File.WriteAllText( path, "old" );
        var chosen = Chosen( path );
        if ( swapped )
        {
            File.Delete( path );
        }

        File.WriteAllText( path, TheirPage );

        var exporter = new PreviewVectorFiles( );
        var error = Assert.Throws<PreviewNameTakenException>( ( ) => exporter.Save( chosen, [Bytes( "new" )], false, CancellationToken.None ) );

        Assert.Contains( "choose another name", error.Message, StringComparison.Ordinal );
        Assert.Equal( TheirPage, File.ReadAllText( path ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>
    /// A file of the same size swapped in with the approved file's last-write time set back is still another file where the filesystem
    /// reports identities, as Linux and NTFS do: it stays, and the save asks for another name.
    /// </summary>
    [Fact]
    public void AnApprovedFileSwappedForOneOfTheSameSizeAndTimeIsNotReplaced( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Chosen.pdf" );
        File.WriteAllText( path, "old" );
        var written = File.GetLastWriteTimeUtc( path );
        var chosen = Chosen( path );

        File.Move( path, directory.File( "Approved.pdf" ) );
        File.WriteAllText( path, "OLD" );
        File.SetLastWriteTimeUtc( path, written );

        var exporter = new PreviewVectorFiles( );
        Assert.Throws<PreviewNameTakenException>( ( ) => exporter.Save( chosen, [Bytes( "new" )], false, CancellationToken.None ) );

        Assert.Equal( "OLD", File.ReadAllText( path ) );
    }

    /// <summary>A file the save dialog asked to replace is replaced, and one that is gone by the save is published as a new file.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFileTheDialogAskedToReplaceIsReplacedOrPublishedWhenItIsGone( bool gone )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Chosen.png" );
        File.WriteAllText( path, "old" );
        var chosen = Chosen( path );
        if ( gone )
        {
            File.Delete( path );
        }

        new PreviewVectorFiles( PreviewDrawingFiles.PngFiles ).Save( chosen, [Bytes( "new" )], false, CancellationToken.None );

        Assert.True( chosen.Replace );
        Assert.Equal( "new", File.ReadAllText( path ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>A folder or a link at the chosen name is refused before anything is written, and stays as it was.</summary>
    [Fact]
    public void AChosenFolderOrLinkIsRefusedBeforeAnythingIsWritten( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var target = directory.File( "Target.pdf" );
        File.WriteAllText( target, "target" );
        var entries = new List<string> { Directory.CreateDirectory( directory.File( "Folder.pdf" ) ).FullName };
        if ( !OperatingSystem.IsWindows( ) )
        {
            entries.Add( File.CreateSymbolicLink( directory.File( "Link.pdf" ), target ).FullName );
        }

        var writes = 0;
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( temporary, write ) =>
            {
                writes++;
                FileOperations.Durable.WriteNewFile( temporary, write );
            }
        };

        foreach ( var entry in entries )
        {
            var error = Record.Exception( ( ) => new PreviewVectorFiles( files ).Save( Chosen( entry ), [Bytes( "new" )], false, CancellationToken.None ) );

            Assert.Contains( "is not a regular file", Assert.IsType<IOException>( error ).Message, StringComparison.Ordinal );
            Assert.True( Path.Exists( entry ) );
        }

        Assert.Equal( 0, writes );
        Assert.Equal( "target", File.ReadAllText( target ) );
        var kept = new[] { directory.File( "Link.pdf" ), target }.Where( File.Exists );
        Assert.Equal( kept, Directory.GetFiles( directory.Root ).Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void BoardFilesPreserveCollisionsAndUseNumberedChosenNames( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        File.WriteAllText( directory.File( "Chosen-1.svg" ), "existing" );

        var saved = new PreviewVectorFiles( ).Save( Chosen( directory.File( "Chosen.svg" ) ), [Bytes( "first" ), Bytes( "second" )], true,
            CancellationToken.None );

        Assert.Equal( [directory.File( "Chosen-1_1.svg" ), directory.File( "Chosen-2.svg" )], saved );
        Assert.Equal( "existing", File.ReadAllText( directory.File( "Chosen-1.svg" ) ) );
        Assert.Equal( "first", File.ReadAllText( saved[0] ) );
        Assert.Equal( "second", File.ReadAllText( saved[1] ) );
    }

    [Fact]
    public void ChosenBoardBasenameIsLiteralAfterLeavingTheDialog( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var path = directory.File( "Notes_%Y_{page}.svg" );

        var saved = new PreviewVectorFiles( ).Save( Chosen( path ), [Bytes( "first" )], true, CancellationToken.None );

        Assert.Equal( [directory.File( "Notes_%Y_{page}-1.svg" )], saved );
    }

    /// <summary>
    /// A batch that fails or is canceled part way never deletes a page it published: the page stays, and the failure names it and its folder
    /// with the error that stopped the batch. The staged temporary of the page that failed is the batch's own and is removed.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedOrCanceledBatchKeepsItsPublishedPagesAndNamesThem( bool cancel )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var stop = new CancellationTokenSource( );

        File.WriteAllText( directory.File( "Chosen-1.svg" ), "existing" );
        var first = directory.File( "Chosen-1_1.svg" );

        var moves = 0;
        var files = FileOperations.Durable with
        {
            Move = ( source, destination, replace ) =>
            {
                if ( ++moves == Publication.Failure )
                {
                    throw new IOException( "Second publication refused" );
                }

                File.Move( source, destination, replace );
                if ( cancel )
                {
                    stop.Cancel( );
                }
            }
        };

        var exporter = new PreviewVectorFiles( files );
        var error = Record.Exception( ( ) => exporter.Save( Chosen( directory.File( "Chosen.svg" ) ), [Bytes( "first" ), Bytes( "second" )], true,
            stop.Token ) );

        var kept = Assert.IsAssignableFrom<IOException>( error );
        Assert.Equal( cancel, kept.InnerException is OperationCanceledException );
        if ( !cancel )
        {
            Assert.Equal( "Second publication refused", kept.InnerException?.Message );
        }

        Assert.Contains( $"stay in {directory.Root}: Chosen-1_1.svg.", kept.Message, StringComparison.Ordinal );
        Assert.Equal( [directory.File( "Chosen-1.svg" ), first], Directory.GetFiles( directory.Root ).Order( StringComparer.Ordinal ) );
        Assert.Equal( "existing", File.ReadAllText( directory.File( "Chosen-1.svg" ) ) );
        Assert.Equal( "first", File.ReadAllText( first ) );
    }

    [Fact]
    public void CanceledSingleWriteKeepsAnExistingDestinationAndRemovesTheTemporary( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var stop = new CancellationTokenSource( );

        var path = directory.File( "Chosen.pdf" );
        File.WriteAllText( path, "old" );

        var files = FileOperations.Durable with
        {
            WriteNewFile = ( temporary, write ) =>
            {
                FileOperations.Durable.WriteNewFile( temporary, write );
                stop.Cancel( );
            }
        };

        Assert.ThrowsAny<OperationCanceledException>( ( ) => new PreviewVectorFiles( files ).Save( Chosen( path ), [Bytes( "new" )], false, stop.Token ) );
        Assert.Equal( "old", File.ReadAllText( path ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>A page whose folder flush fails is published all the same, so it stays and the failure names it.</summary>
    [Fact]
    public void ADirectoryFlushFailureKeepsThePublishedPageAndNamesIt( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var files = FileOperations.Durable with
        {
            FlushDirectory = _ => throw new IOException( "Flush failed" )
        };

        var error = Record.Exception( ( ) => new PreviewVectorFiles( files ).Save( Chosen( directory.File( "Chosen.svg" ) ), [Bytes( "first" )], true,
            CancellationToken.None ) );

        var kept = Assert.IsAssignableFrom<IOException>( error );
        Assert.Equal( "Flush failed", kept.InnerException?.Message );
        Assert.Contains( "Chosen-1.svg", kept.Message, StringComparison.Ordinal );
        Assert.Equal( [directory.File( "Chosen-1.svg" )], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>
    /// Every page published before the failure stays, in page order in the report, even one another program replaced meanwhile: the batch
    /// never deletes a published name, so it cannot remove that program's file either.
    /// </summary>
    [Fact]
    public void AFailureKeepsEveryPublishedPageEvenOneAnotherProgramReplaced( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var first = directory.File( "Chosen-1.svg" );
        var second = directory.File( "Chosen-2.svg" );
        var moves = 0;
        var files = FileOperations.Durable with
        {
            Move = ( source, destination, replace ) =>
            {
                if ( ++moves == Publication.ThirdPage )
                {
                    var theirs = directory.File( "Theirs.svg" );
                    File.WriteAllText( theirs, TheirPage );
                    File.Move( theirs, first, overwrite: true );

                    throw new IOException( "Third publication refused" );
                }

                File.Move( source, destination, replace );
            }
        };

        var error = Record.Exception( ( ) => new PreviewVectorFiles( files ).Save( Chosen( directory.File( "Chosen.svg" ) ),
            [Bytes( "first" ), Bytes( "second" ), Bytes( "third" )], true, CancellationToken.None ) );

        var kept = Assert.IsAssignableFrom<IOException>( error );
        Assert.Equal( "Third publication refused", kept.InnerException?.Message );
        Assert.Contains( $"stay in {directory.Root}: Chosen-1.svg, Chosen-2.svg.", kept.Message, StringComparison.Ordinal );
        Assert.Equal( [first, second], Directory.GetFiles( directory.Root ).Order( StringComparer.Ordinal ) );
        Assert.Equal( TheirPage, File.ReadAllText( first ) );
        Assert.Equal( "second", File.ReadAllText( second ) );
    }

    /// <summary>A batch that fails before it publishes a page reports the failure as it is and leaves no staged temporary.</summary>
    [Fact]
    public void AFailureBeforeTheFirstPageIsReportedAsItIsAndLeavesNothing( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var refused = new IOException( "First publication refused" );
        var files = FileOperations.Durable with
        {
            Move = ( _, _, _ ) => throw refused
        };

        var error = Record.Exception( ( ) => new PreviewVectorFiles( files ).Save( Chosen( directory.File( "Chosen.svg" ) ), [Bytes( "first" )], true,
            CancellationToken.None ) );

        Assert.Same( refused, error );
        Assert.Empty( Directory.GetFiles( directory.Root ) );
    }

    [Fact]
    public void WindowsExportsReachAFolderThatProfileStorageRefusesAndInheritItsPermissions( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            Assert.Skip( "This exercises the Windows export writer." );

            return;
        }

        using var directory = new PreviewTemporaryDirectory( );
        var pdf = @"\\?\" + directory.File( "Chosen.pdf" );
        Assert.Throws<IOException>( ( ) => NativeFiles.Exists( pdf ) );

        var saved = new PreviewVectorFiles( ).Save( Chosen( pdf ), [Bytes( "pdf" )], false, CancellationToken.None ).Concat(
            new PreviewVectorFiles( ).Save( Chosen( @"\\?\" + directory.File( "Board.svg" ) ), [Bytes( "first" ), Bytes( "second" )], true,
                CancellationToken.None ) ).ToArray( );

        Assert.Equal( ["pdf", "first", "second"], saved.Select( File.ReadAllText ) );
        foreach ( var path in saved )
        {
            Assert.False( new FileInfo( path ).GetAccessControl( ).AreAccessRulesProtected );
        }
    }

    private static byte[] Bytes( string value ) => Encoding.UTF8.GetBytes( value );

    /// <summary>The save dialog's answer for <paramref name="path"/>, as it is when the dialog returns.</summary>
    private static PreviewChosenFile Chosen( string path ) => PreviewChosenFile.Of( path )!;

    /// <summary>Another program's page.</summary>
    private const string TheirPage = "their";

    private static class Publication
    {
        internal const int Failure = 2;

        internal const int ThirdPage = 3;
    }
}
