using Avalonia;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsDisplayIdentityTests
{
    [Fact]
    public void EqualModelNamesStayDistinctAndGdiAliasChangesDoNotChangeTargets( )
    {
        var first = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ),
            Path( Right, TargetB )
        ] );
        var paths = new[]
        {
            Path( Left, TargetB.ToLowerInvariant( ) ),
            Path( Right, TargetA )
        };
        var docked = WindowsDisplayIdentities.Attach( [Left, Right], paths );

        Assert.All( first, display => Assert.Equal( WindowsDisplayIdentityStatus.Identified, display.WindowsIdentity!.Status ) );
        Assert.NotEqual( first[0].WindowsIdentity!.TargetId, first[1].WindowsIdentity!.TargetId );
        Assert.Equal( first[0].WindowsIdentity!.TargetId, docked[1].WindowsIdentity!.TargetId );
        Assert.Equal( first[1].WindowsIdentity!.TargetId, docked[0].WindowsIdentity!.TargetId );
        Assert.Equal( (Left.Id, Left.Bounds, Left.OutputName), (docked[0].Id, docked[0].Bounds, docked[0].OutputName) );
        Assert.Equal( (Right.Id, Right.Bounds, Right.OutputName), (docked[1].Id, docked[1].Bounds, docked[1].OutputName) );
    }

    [Fact]
    public void TwoActiveTargetPathsForOneSourceProduceOneMirroredDisplay( )
    {
        var attached = WindowsDisplayIdentities.Attach( [Left],
        [
            Path( Left, TargetA ),
            Path( Left, TargetB )
        ] );

        var mirrored = Assert.Single( attached ).WindowsIdentity!;
        Assert.Equal( WindowsDisplayIdentityStatus.Mirrored, mirrored.Status );
        Assert.Null( mirrored.TargetId );
    }

    [Fact]
    public void VirtualCloneGroupsCannotBePinnedToAPhysicalTarget( )
    {
        var attached = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ) with { Bounds = null, CloneGroup = 1 },
            Path( Right, TargetB ) with { Bounds = null, CloneGroup = 1 }
        ] );

        Assert.All( attached, display =>
        {
            Assert.Equal( WindowsDisplayIdentityStatus.Mirrored, display.WindowsIdentity!.Status );
            Assert.Null( display.WindowsIdentity.TargetId );
        } );
    }

    /// <summary>
    /// With DISPLAYCONFIG_PATH_SUPPORT_VIRTUAL_MODE the source's mode index is a union of <c>cloneGroupId</c> in the low 16 bits and
    /// <c>sourceModeInfoIdx</c> in the high 16 bits, either 0xFFFF when absent; without it the whole value is <c>modeInfoIdx</c>.
    /// Windows uses <c>cloneGroupId</c> only when the source mode index is not specified, so a valid index leaves the low word unread.
    /// </summary>
    [Theory]
    [InlineData( VirtualMode, 0x0002_0001u, 2u, NoCloneGroup )]
    [InlineData( VirtualMode, 0x0000_0000u, 0u, NoCloneGroup )]
    [InlineData( VirtualMode, 0x0001_FFFFu, 1u, NoCloneGroup )]
    [InlineData( VirtualMode | ActivePath, 0x0003_0002u, 3u, NoCloneGroup )]
    [InlineData( VirtualMode, 0xFFFF_0004u, 0xFFFFu, 4 )]
    [InlineData( VirtualMode, 0xFFFF_0000u, 0xFFFFu, 0 )]
    [InlineData( VirtualMode | ActivePath, 0xFFFF_0002u, 0xFFFFu, 2 )]
    [InlineData( VirtualMode, 0xFFFF_FFFFu, 0xFFFFu, NoCloneGroup )]
    [InlineData( ActivePath, 0x0000_0005u, 5u, NoCloneGroup )]
    [InlineData( ActivePath, 0x0002_0001u, 0x0002_0001u, NoCloneGroup )]
    public void AVirtualModePathReadsItsCloneGroupOnlyWithoutASourceModeIndex( uint flags, uint modeInfo, uint modeIndex, int cloneGroup )
    {
        var slots = WindowsActiveDisplays.SourceModeSlots( flags, modeInfo );

        Assert.Equal( modeIndex, slots.ModeIndex );
        Assert.Equal( cloneGroup == NoCloneGroup ? null : ( ushort? ) cloneGroup, slots.CloneGroup );
    }

    [Fact]
    public void ExtendedDisplaysWithEqualUnusedCloneWordsKeepTheirTargets( )
    {
        var extended = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ) with { CloneGroup = CloneGroupOf( 0x0000_0001u ) },
            Path( Right, TargetB ) with { CloneGroup = CloneGroupOf( 0x0001_0001u ) }
        ] );
        var cloned = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ) with { Bounds = null, CloneGroup = CloneGroupOf( 0xFFFF_0001u ) },
            Path( Right, TargetB ) with { Bounds = null, CloneGroup = CloneGroupOf( 0xFFFF_0001u ) }
        ] );

        Assert.All( extended, display => Assert.Equal( WindowsDisplayIdentityStatus.Identified, display.WindowsIdentity!.Status ) );
        Assert.NotEqual( extended[0].WindowsIdentity!.TargetId, extended[1].WindowsIdentity!.TargetId );
        Assert.All( cloned, display =>
        {
            Assert.Equal( WindowsDisplayIdentityStatus.Mirrored, display.WindowsIdentity!.Status );
            Assert.Null( display.WindowsIdentity.TargetId );
        } );
    }

    [Fact]
    public void RepeatedDevicePathsOrPlacementsCannotBePersisted( )
    {
        var duplicate = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ),
            Path( Right, TargetA.ToLowerInvariant( ) )
        ] );
        var ambiguousPlacements = WindowsDisplayIdentities.Attach( [Left, Right with { OutputName = Left.OutputName }],
        [
            Path( Left, TargetA )
        ] );

        Assert.All( duplicate.Concat( ambiguousPlacements ), display =>
        {
            Assert.Equal( WindowsDisplayIdentityStatus.Ambiguous, display.WindowsIdentity!.Status );
            Assert.Null( display.WindowsIdentity.TargetId );
        } );
    }

    [Fact]
    public void MissingIdentityOrMismatchedNativeGeometryLeavesPlacementUsable( )
    {
        var attached = WindowsDisplayIdentities.Attach( [Left, Right],
        [
            Path( Left, TargetA ) with { Bounds = new PixelRect( -1600, 0, 1600, 900 ) },
            Path( Right, "" )
        ] );

        Assert.All( attached, display =>
        {
            Assert.Equal( WindowsDisplayIdentityStatus.Unavailable, display.WindowsIdentity!.Status );
            Assert.Null( display.WindowsIdentity.TargetId );
        } );
        Assert.Equal( Left.Bounds, attached[0].Bounds );
        Assert.Equal( Right.Bounds, attached[1].Bounds );
    }

    [Fact]
    public void ActiveWindowsDesktopReportsSourceNamesAndGeometryWithoutOpeningAWindow( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            Assert.Skip( "The native display snapshot uses Windows." );

            return;
        }

        var paths = WindowsActiveDisplays.Read( );
        Assert.SkipWhen( paths.Count == 0, "This Windows session could not read an active desktop topology." );
        Assert.Contains( paths, path => !string.IsNullOrEmpty( path.Alias ) );

        // A hosted runner's Hyper-V display names its source but has no desktop mode. Anywhere else a source without geometry is a decoding fault.
        Assert.SkipWhen( OnHostedRunner && paths.All( path => path.Bounds is null ), "This hosted runner's virtual display reports no geometry." );
        Assert.Contains( paths, path => !string.IsNullOrEmpty( path.Alias ) && path.Bounds is { Width: > 0, Height: > 0 } );
    }

    private static bool OnHostedRunner => Environment.GetEnvironmentVariable( RunnerEnvironment ) == HostedRunner;

    private static ushort? CloneGroupOf( uint modeInfo ) => WindowsActiveDisplays.SourceModeSlots( VirtualMode, modeInfo ).CloneGroup;

    private static WindowsDisplayPath Path( PreviewDisplay display, string device ) =>
        new( display.OutputName, display.Bounds, device, "Identical model" );

    private static readonly PreviewDisplay Left = new( 1, "Display", new( -1920, 0, 1920, 1080 ), 1.5, 1.5 )
    {
        OutputName = @"\\.\DISPLAY1"
    };

    private static readonly PreviewDisplay Right = new( 2, "Display", new( 0, 0, 2560, 1440 ), 1, 1, true )
    {
        OutputName = @"\\.\DISPLAY2"
    };

    private const uint ActivePath = 0x1; // DISPLAYCONFIG_PATH_ACTIVE

    private const uint VirtualMode = 0x8; // DISPLAYCONFIG_PATH_SUPPORT_VIRTUAL_MODE

    private const int NoCloneGroup = -1;

    /// <summary>The variable GitHub Actions sets on every runner, and its value on a GitHub-hosted one.</summary>
    private const string RunnerEnvironment = "RUNNER_ENVIRONMENT";

    private const string HostedRunner = "github-hosted";

    private const string TargetA = @"\\?\DISPLAY#MODEL#A";

    private const string TargetB = @"\\?\DISPLAY#MODEL#B";
}
