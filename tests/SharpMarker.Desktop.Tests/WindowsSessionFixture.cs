using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

/// <summary>The profile, drawings and panel that the Windows session start tests share.</summary>
internal static class WindowsSessionFixture
{
    internal static void SaveDrawing( string path, Session drawing, IReadOnlyDictionary<AssetId, byte[]>? images = null )
    {
        using var store = new SessionStore( path );
        using var saved = store.Save( drawing, 0, images ).Value;
        Assert.NotNull( saved );
    }

    /// <summary>A windowed panel on the test profile. <paramref name="time"/> is its clock, which also times recovery's lease retries.</summary>
    internal static PreviewPanel Panel( PreviewTemporaryDirectory directory, PreviewSession session, IPreviewDialogs? dialogs = null,
        TimeProvider? time = null ) =>
        new( new PreviewPanelOptions( Windowed: true ) { SettingsPath = directory.File( "settings.json" ), WindowedSample = false }, ( ) => { },
            session, new PreviewPanelServices { Dialogs = dialogs, Time = time } );

    internal static void SaveConfiguration( PreviewTemporaryDirectory directory, SessionConfig session ) =>
        new PreviewProfile( directory.Root ).PrepareConfig( PreviewProfile.DefaultConfig with { Session = session } )( );

    internal static Task WaitForRecoveryAsync( IPreviewRecoveryHost host, PreviewSession session ) =>
        PreviewTestDispatcher.WaitUntilAsync( ( ) => IsRecoveryReady( host, session ), "Windows session recovery to finish" );

    private static bool IsRecoveryReady( IPreviewRecoveryHost host, PreviewSession session ) =>
        !host.Busy && host.HasProfile && session.Preferences.DefaultSessionConfigReadable && host.SessionFiles.DefaultReady;
}
