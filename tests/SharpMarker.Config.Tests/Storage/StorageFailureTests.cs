using System.Runtime.Versioning;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>What a failed storage operation tells the user apart: each cause has another remedy.</summary>
public sealed class StorageFailureTests
{
    [Theory]
    [InlineData( 28, StorageFailureCause.DiskFull )]
    [InlineData( unchecked(( int ) 0x80070070), StorageFailureCause.DiskFull )]
    [InlineData( unchecked(( int ) 0x80070027), StorageFailureCause.DiskFull )]
    [InlineData( 1, StorageFailureCause.NotPermitted )]
    [InlineData( 13, StorageFailureCause.NotPermitted )]
    [InlineData( 30, StorageFailureCause.NotPermitted )]
    [InlineData( unchecked(( int ) 0x80070013), StorageFailureCause.NotPermitted )]
    [InlineData( 5, StorageFailureCause.Other )]
    [InlineData( 2, StorageFailureCause.Other )]
    public void TheSystemCodeGivesTheCause( int code, StorageFailureCause expected )
    {
        var path = Path.Combine( Path.GetTempPath( ), "session.wayscriber" );
        var error = new IOException( "The system refused.", code );

        var failure = StorageFailure.From( path, error );

        Assert.Equal( expected, failure.Cause );
        Assert.Equal( path, failure.Path );
        Assert.Same( error, failure.Exception );
    }

    [Fact]
    public void AFullQuotaIsAFullDisk( )
    {
        var code = OperatingSystem.IsMacOS( ) ? 69 : 122;

        Assert.Equal( StorageFailureCause.DiskFull, StorageFailure.From( Path.GetTempPath( ), new IOException( "Quota", code ) ).Cause );
    }

    [Fact]
    public void AWrappedFailureKeepsTheCauseInside( )
    {
        var full = new IOException( "No space left on device", 28 );
        var wrapped = new PublicationCleanupException( Path.GetTempPath( ), full, new IOException( "Cannot remove", 5 ) );

        var failure = StorageFailure.From( Path.GetTempPath( ), wrapped );

        Assert.Equal( StorageFailureCause.DiskFull, failure.Cause );
        Assert.Same( wrapped, failure.Exception );
    }

    [Fact]
    public void AMissingFolderIsToldApartFromAMissingFile( )
    {
        var file = Path.Combine( Path.GetTempPath( ), Guid.NewGuid( ).ToString( ), "session.wayscriber" );
        var missing = Assert.Throws<DirectoryNotFoundException>( ( ) => File.WriteAllText( file, "" ) );

        Assert.Equal( StorageFailureCause.FolderMissing, StorageFailure.From( file, missing ).Cause );
        Assert.Equal( StorageFailureCause.FolderMissing, StorageFailure.From( file, new IOException( "Missing", 2 ) ).Cause );
    }

    [Fact]
    public void OtherExceptionsWithACause( )
    {
        var path = Path.GetTempPath( );

        Assert.Equal( StorageFailureCause.NotPermitted, StorageFailure.From( path, new UnauthorizedAccessException( ) ).Cause );
        Assert.Equal( StorageFailureCause.TooLarge, StorageFailure.From( path, new FileTooLargeException( path, 1 ) ).Cause );
    }

    /// <summary>The code a real write to a full device fails with.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    [SupportedOSPlatform( "linux" )]
    public void AWriteToAFullDeviceIsADiskFullFailure( )
    {
        const string FullDevice = "/dev/full";
        var error = Assert.ThrowsAny<IOException>( ( ) => FillDevice( FullDevice ) );

        Assert.Equal( StorageFailureCause.DiskFull, StorageFailure.From( FullDevice, error ).Cause );
    }

    private static void FillDevice( string device )
    {
        using var stream = new FileStream( device, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0 );
        stream.Write( [1] );
    }
}
