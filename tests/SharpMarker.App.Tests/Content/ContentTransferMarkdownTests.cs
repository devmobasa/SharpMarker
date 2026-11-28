using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class ContentTransferMarkdownTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private const string Text = "第一行\nSecond 👩🏽‍💻";

    [Theory]
    [InlineData( true, false, false )]
    [InlineData( true, true, false )]
    [InlineData( false, false, false )]
    [InlineData( true, false, true )]
    [InlineData( true, true, true )]
    public async Task ClipboardExecutorWritesUtf8MarkdownOrStructuredShapesAndReportsFailure( bool markdown, bool fail, bool fallback )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-markdown-copy-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new AppConfig { Session = new( ) { Save = false, AutosaveSeconds = 0 }, Daemon = new( ) { Tray = false } } ).Success );
            using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo 'text/plain;charset=utf-8'; else cat \"$0.value\"; fi\n" );
            var clipboardText = fallback ? "hello\n" : Text;
            File.WriteAllText( reader.Path + ".value", clipboardText );
            var script = fail ? "cat > /dev/null\nexit 1\n" : "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n";
            if ( fallback )
            {
                script = "if [ \"$2\" = application/x-wayscriber-shapes ]; then cat >/dev/null; exit 1; fi\n" + script;
            }

            using var writer = new StandInTool( script );
            using var app = new ActiveApplication( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ), ApplicationLanguages.Shipped,
                new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync, root.FullName, TestDesktopTools.Create( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", PrivateInstance )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", PrivateInstance )!.GetValue( app )!;
            var clipboard = new ClipboardService( TimeProvider.System, reader: reader.Path, writer: writer.Path );
            typeof( ContentTransfer ).GetField( "_clipboard", PrivateInstance )!.SetValue( app.Content, clipboard );
            app.Run( controller.Execute( CommandNames.PasteShapes ) );
            DrainClipboard( controller, queue, app );
            var before = controller.State.Session;
            var selected = controller.State.Selection;
            if ( fallback )
            {
                var channel = ( ShapeClipboardChannel ) typeof( ContentTransfer ).GetProperty( "ShapesClipboard", PrivateInstance )!.GetValue( app.Content )!;
                var rectangle = new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = default,
                    Style = before.Tools.StyleFor( Tool.Rectangle ),
                    Size = new( 50, 40 )
                };

                var copy = channel.CopyAsync( new( Guid.NewGuid( ), 1, [rectangle], [] ), TestContext.Current.CancellationToken );
                ShutdownWait.For( copy, TimeSpan.FromSeconds( 10 ) );
                Assert.False( await copy );
                var read = channel.ReadAsync( TestContext.Current.CancellationToken );
                ShutdownWait.For( read, TimeSpan.FromSeconds( 10 ) );
                Assert.IsType<RectangleShape>( Assert.Single( (await read).Shapes!.Shapes ) );
            }

            app.Run( controller.Execute( markdown ? CommandNames.CopyAsMarkdown : CommandNames.CopyShapes ) );
            DrainClipboard( controller, queue, app );
            if ( fail )
            {
                Assert.Equal( "The clipboard copy failed; try again", controller.State.Notices.Text );
            }
            else if ( markdown )
            {
                Assert.Equal( "text/plain;charset=utf-8", File.ReadAllText( writer.Path + ".mime" ) );
                var expectedMarkdown = fallback ? "hello\n" : "第一行  \nSecond 👩🏽‍💻\n";
                Assert.Equal( Encoding.UTF8.GetBytes( expectedMarkdown ), File.ReadAllBytes( writer.Path + ".bytes" ) );
                Assert.Equal( "Copied 1 text item as Markdown", controller.State.Notices.Text );
            }
            else
            {
                Assert.Equal( "application/x-wayscriber-shapes", File.ReadAllText( writer.Path + ".mime" ) );
                var content = ShapeClipboardCodec.Decode( File.ReadAllBytes( writer.Path + ".bytes" ), TestContext.Current.CancellationToken );
                Assert.NotNull( content.Value );
                Assert.Equal( Text, Assert.IsType<TextShape>( Assert.Single( content.Value.Shapes ) ).Text );
            }

            Assert.Same( before, controller.State.Session );
            Assert.Equal( selected, controller.State.Selection );
            if ( fallback )
            {
                // The external tool returns exactly the same bytes and MIME after this successful replacement.
                if ( !fail )
                {
                    Assert.Equal( File.ReadAllBytes( reader.Path + ".value" ), File.ReadAllBytes( writer.Path + ".bytes" ) );
                }

                app.Run( controller.Execute( CommandNames.PasteShapes ) );
                DrainClipboard( controller, queue, app );
                if ( fail )
                {
                    Assert.IsType<RectangleShape>( controller.State.Scene.Shapes[1] );
                }
                else
                {
                    Assert.All( controller.State.Scene.Shapes, shape => Assert.IsType<TextShape>( shape ) );
                }

                Assert.Equal( 2, controller.State.Scene.Shapes.Length );
            }

            Assert.Null( app.Showing.Overlay );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void DrainClipboard( InteractionController controller, OwnerCompletionQueue<OwnerResult> queue, ActiveApplication app )
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) && DateTime.UtcNow < deadline )
        {
            queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
            queue.Drain( app.Handle );
        }

        Assert.False( controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
    }
}
