using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The tray menu while the Mac recorder runs.</summary>
public sealed class TrayRecordingTests
{
    [AvaloniaFact]
    public async Task TheTrayArmsItsClockOnlyUntilRecordingEnds( )
    {
        var clock = new ManualTimeProvider( );
        using var files = PreviewTemporaryDirectory.ForExports( );
        using var session = ScreenRecordingLifetimeTests.Session( files, new RecordingTestBackend( ), clock );
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        using var closing = PanelTestFactory.Closing( panel );
        session.RecordingDisplayRequested = ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget );
        using var menu = new PreviewMenu( Application.Current!, panel, session );
        var field = typeof( PreviewMenu ).GetField( "_refresh", BindingFlags.Instance | BindingFlags.NonPublic );
        var timer = Assert.IsType<DispatcherTimer>( field?.GetValue( menu ) );
        var statusField = typeof( PreviewMenu ).GetField( "_status", BindingFlags.Instance | BindingFlags.NonPublic );
        var status = Assert.IsType<TrayStatus>( statusField?.GetValue( menu ) );
        var header = Assert.IsType<NativeMenuItem>( menu.CreateMenu( ).Items[0] );

        Assert.False( timer.IsEnabled );

        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        session.Apply( Outcome.Ignored );

        Assert.Equal( "Recording 00:02", header.Header );
        Assert.True( timer.IsEnabled );

        var deadline = Assert.IsType<long>( status.RefreshAt );
        clock.OnStamp = ( ) => clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        for ( var offset = 0; offset < 4; offset++ )
        {
            session.Handle( new PointerMoved( clock.Timestamp, new( 300 + offset, 200 ), PointerButtons.None, Modifiers.None ) );

            Assert.Equal( deadline, status.RefreshAt );
        }

        clock.OnStamp = null;
        session.Execute( CommandNames.RecordScreen );
        await session.RecordingWork;
        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        session.Apply( Outcome.Ignored );

        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.StartsWith( "Hidden", header.Header );
        Assert.False( timer.IsEnabled );
        Assert.True( File.Exists( Path.Combine( files.File( "saved" ), "Recording.mp4" ) ) );

        await session.ShutdownRecordingAsync( );
    }
}
