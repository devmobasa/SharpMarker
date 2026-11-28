using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>Settings, drawings, exports, logs and installs share path admission, so its refusal states the path's requirement alone.</summary>
public sealed class WindowsPathAdmissionTests
{
    [Fact]
    public void ANetworkPathIsRefusedWithoutNamingSettings( )
    {
        var error = Assert.Throws<IOException>( ( ) => WindowsPathAdmission.PathOnLocalDisk( @"\\server\share\drawing.wayscriber" ) );

        Assert.Equal( "This path must be an ordinary path on a local drive.", error.Message );
    }

    [Theory]
    [InlineData( DriveType.Fixed, "exFAT" )]
    [InlineData( DriveType.Fixed, "ReFS" )]
    [InlineData( DriveType.Removable, "NTFS" )]
    [InlineData( DriveType.Network, "NTFS" )]
    public void ADriveThatIsNotLocalNtfsIsRefusedWithoutNamingSettings( DriveType type, string format )
    {
        var error = Assert.Throws<IOException>( ( ) => WindowsPathAdmission.RequireLocalNtfs( type, ( ) => format ) );

        Assert.Equal( "This path must be on a local NTFS drive.", error.Message );
    }

    [Fact]
    public void AFixedNtfsDriveIsAdmittedAndAnotherDriveIsRefusedBeforeItsFormatIsRead( )
    {
        WindowsPathAdmission.RequireLocalNtfs( DriveType.Fixed, ( ) => "ntfs" );

        var error = Assert.Throws<IOException>( ( ) =>
            WindowsPathAdmission.RequireLocalNtfs( DriveType.Removable, ( ) => throw new InvalidOperationException( "The drive is not ready." ) ) );
        Assert.Equal( "This path must be on a local NTFS drive.", error.Message );
    }
}
