using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void TheTrayCopiesTheTextReportAndSaysSoWhileHidden( )
    {
        using var writer = new StandInTool( "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.text\"\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = new Daemon( tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path },
            debugInfo: _ => Task.FromResult( Report( ) ) );
        daemon.UseClipboard( new ClipboardService( TimeProvider.System, writer: writer.Path ) );

        daemon.Handle( new TrayRequested( new( "copy_debug_info" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );

        Assert.Equal( DoctorTextReport.Format( Report( ), new EnglishDoctorText( ) ), File.ReadAllText( writer.Path + ".text" ) );
        Assert.Equal( "text/plain;charset=utf-8", File.ReadAllText( writer.Path + ".mime" ) );
        Assert.Contains( "Copy debug info Debug info copied · paste it into a bug report", File.ReadAllText( notifier.Path + ".calls" ),
            StringComparison.Ordinal );

        Assert.Null( daemon.Overlay );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AFailedCopySaysTheReportWasNotCopied( )
    {
        using var writer = new StandInTool( "exit 1\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = new Daemon( tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path },
            debugInfo: _ => Task.FromResult( Report( ) ) );
        daemon.UseClipboard( new ClipboardService( TimeProvider.System, writer: writer.Path ) );

        daemon.Handle( new TrayRequested( new( "copy_debug_info" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );

        Assert.Contains( "Debug info could not be copied to the clipboard", File.ReadAllText( notifier.Path + ".calls" ), StringComparison.Ordinal );
    }

    internal static DoctorReport Report( ) => new( 1, new( 2026, 10, 29, 9, 0, 0, TimeSpan.Zero ), new( "0.1.0", null, "linux-x64", true, ".NET", null ),
        new( "Hyprland", "wayland", "wayland-1", null ), new( DoctorReach.Unset, null, [] ), new( DoctorReach.Unset, null, [] ), [],
        new( new( DoctorReach.Unset, null, null ), new( true, 1, 60 ),
            new( SetupFileState.NotInstalled, SetupFileState.NotInstalled, null, null, null ) ), new( DoctorHyprlandState.NotHyprland, null, [] ), [],
        new( UiLanguageNames.English, UiLanguageNames.Automatic, null, null ) );
}
