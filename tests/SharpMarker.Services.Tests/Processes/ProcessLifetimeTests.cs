using System.Diagnostics;
using System.Reflection;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "MacKnownFailure" )]
public sealed class ProcessLifetimeTests
{
    [Theory]
    [InlineData( ChildLifetime.Owned, false, false, true )]
    [InlineData( ChildLifetime.Owned, true, false, true )]
    [InlineData( ChildLifetime.SurviveParent, false, true, false )]
    [InlineData( ChildLifetime.SurviveParent, false, false, false )]
    public void OwnedBoundedAndInteractiveHelpersAndSurvivingClipboardAndRecorderSetTheirNativeLifetime(
        ChildLifetime lifetime, bool interactive, bool clipboard, bool killOnParentExit )
    {
        var deadline = interactive || lifetime == ChildLifetime.SurviveParent && !clipboard ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds( 1 );
        var limits = new ProcessLimits( deadline, HoldInputOpen: interactive, DetachedAfterSuccess: clipboard, Lifetime: lifetime );
        var start = StartInfo( limits );
        Assert.Equal( killOnParentExit, start.KillOnParentExit );
        Assert.False( start.UseShellExecute );
        Assert.Equal( interactive, start.RedirectStandardInput );
    }

    [Theory]
    [InlineData( null, false )]
    [InlineData( CompanionKind.Settings, false )]
    [InlineData( CompanionKind.About, true )]
    public void SettingsStartOptionsAllowSurvivalWhileAboutRemainsOwned( CompanionKind? kind, bool killOnParentExit )
    {
        var runner = kind is { } companion ? new ConfiguratorRunner( companion ) : new ConfiguratorRunner( );
        var factory = typeof( ConfiguratorRunner ).GetMethod( "Limits", BindingFlags.NonPublic | BindingFlags.Instance );
        Assert.NotNull( factory );

        var limits = Assert.IsType<ProcessLimits>( factory.Invoke( runner, null ) );
        var start = StartInfo( limits );
        Assert.Equal( killOnParentExit, start.KillOnParentExit );
        Assert.True( start.RedirectStandardInput );
        Assert.Equal( Timeout.InfiniteTimeSpan, limits.Deadline );
        Assert.Equal( TimeSpan.FromSeconds( 2 ), limits.InputCloseGrace );
    }

    private static ProcessStartInfo StartInfo( ProcessLimits limits )
    {
        var factory = typeof( ProcessRunner ).GetMethod( "StartInfo", BindingFlags.NonPublic | BindingFlags.Static );
        Assert.NotNull( factory );

        var options = factory.Invoke( null, ["helper", Array.Empty<string>( ), limits.HoldInputOpen, null, limits] );

        return Assert.IsType<ProcessStartInfo>( options );
    }
}
