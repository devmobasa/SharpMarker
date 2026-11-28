using System.Reflection;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class ContentTransferClipboardTests
{
    private const int SettingsWriteTimeoutSeconds = 10;

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData( false, "text/plain;charset=utf-8", "# text\n", "# text" )]
    [InlineData( false, "text/plain", "fallback", "fallback" )]
    [InlineData( true, "text/plain;charset=utf-8", "- note", "note" )]
    [InlineData( true, "text/plain", "[x] fallback", "☑ fallback" )]
    public void ApplicationClipboardEffectsPublishTextAndNotesThroughTheOwner( bool notes, string mime, string payload, string expected )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-canvas-paste-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new AppConfig { Session = new( ) { Save = false, AutosaveSeconds = 0 }, Daemon = new( ) { Tray = false } } ).Success );
            using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then cat \"$0.types\"; else cat \"$0.value\"; fi\n" );
            File.WriteAllText( reader.Path + ".types", mime );
            File.WriteAllText( reader.Path + ".value", payload );
            using var app = new ActiveApplication( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ), ApplicationLanguages.Shipped,
                new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync, root.FullName, TestDesktopTools.Create( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", PrivateInstance )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", PrivateInstance )!.GetValue( app )!;
            var clipboard = new ClipboardService( TimeProvider.System, reader: reader.Path );
            typeof( ContentTransfer ).GetField( "_clipboard", PrivateInstance )!.SetValue( app.Content, clipboard );
            app.Run( controller.Execute( notes ? CommandNames.PasteAsNotes : CommandNames.PasteShapes ) );
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) && DateTime.UtcNow < deadline )
            {
                queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
                queue.Drain( app.Handle );
            }

            Assert.False( controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
            Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( controller.State.Scene.Shapes ) ).Text );
            Assert.Single( controller.State.Selection );
            Assert.Single( controller.State.Session.Histories[controller.State.Scene.Id].Undo );
            Assert.Null( app.Showing.Overlay );

            // This fixture bypasses loop shutdown. Finish its queued writes without leaving the native context's owner thread.
            ShutdownWait.For( app.Settings.Work, TimeSpan.FromSeconds( SettingsWriteTimeoutSeconds ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
