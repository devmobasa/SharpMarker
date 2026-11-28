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
public sealed class ContentTransferShapeTextTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private const int CompletionTimeoutSeconds = 10;

    [Theory]
    [InlineData( true, "application/x-wayscriber-shapes" )]
    [InlineData( false, "application/x-wayscriber-shapes" )]
    public void ShapeOffersRefuseNotesAndEditorPasteWithoutReadingTheirText( bool notes, string mime )
    {
        AssertTextPaste( notes, mime + "\ntext/plain\ntext/plain;charset=utf-8", "{\"kind\":\"wayscriber.shapes\"}"u8.ToArray( ), ["--list-types"] );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void LegacyShapesReplacingOrdinaryTextBetweenNegotiationAndReadingCannotPasteAsText( bool notes )
    {
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 40, 20 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle )
        };

        var payload = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [shape], [] ), TestContext.Current.CancellationToken );
        var read = notes ? "--type text/plain --no-newline" : "--type text --no-newline";

        // Each helper call sees a different offer: negotiation sees ordinary text, the read sees a legacy shape copy's text alias.
        AssertTextPaste( notes, "text/plain", payload, ["--list-types", read] );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void OrdinaryJsonWithANestedShapeMarkerStillPastesAsNotesAndEditorText( bool notes )
    {
        const string text = "{\"kind\":\"another.application\",\"nested\":{\"kind\":\"wayscriber.shapes\"}}";
        var read = notes ? "--type text/plain --no-newline" : "--type text --no-newline";

        AssertTextPaste( notes, "text/plain", Encoding.UTF8.GetBytes( text ), ["--list-types", read], text );
    }

    private static void AssertTextPaste( bool notes, string types, byte[] payload, string[] expectedCalls, string? expectedText = null )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-shape-text-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new AppConfig { Session = new( ) { Save = false, AutosaveSeconds = 0 }, Daemon = new( ) { Tray = false } } ).Success );
            using var reader = new StandInTool( "echo \"$*\" >> \"$0.calls\"\n" +
                                               "if [ \"$1\" = --list-types ]; then cat \"$0.types\"; else cat \"$0.value\"; fi\n" );
            File.WriteAllText( reader.Path + ".types", types );
            File.WriteAllBytes( reader.Path + ".value", payload );
            using var app = new ActiveApplication( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ), ApplicationLanguages.Shipped,
                new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync, root.FullName, TestDesktopTools.Create( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", PrivateInstance )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", PrivateInstance )!.GetValue( app )!;
            var clipboard = new ClipboardService( TimeProvider.System, reader: reader.Path );
            typeof( ContentTransfer ).GetField( "_clipboard", PrivateInstance )!.SetValue( app.Content, clipboard );
            if ( !notes )
            {
                BeginSelectedEditorText( controller );
            }

            var before = controller.State.Session;
            if ( notes )
            {
                app.Run( controller.Execute( CommandNames.PasteAsNotes ) );
            }
            else
            {
                app.Run( controller.Handle( new KeyEvent( 0, KeyCode.V, "v", true, false, Modifiers.Ctrl ) ) );
            }

            var slot = notes ? OperationSlot.ShapeClipboard : OperationSlot.TextPaste;
            DrainPaste( app, controller, queue, slot );
            Assert.Equal( expectedCalls, File.ReadAllLines( reader.Path + ".calls" ) );
            if ( expectedText is null )
            {
                Assert.Same( before, controller.State.Session );
                if ( notes )
                {
                    Assert.Equal( "The clipboard holds no text that can be pasted", controller.State.Notices.Text );
                }
            }

            if ( !notes )
            {
                controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
                Assert.Equal( expectedText ?? "keep this text", Assert.IsType<TextShape>( Assert.Single( controller.State.Scene.Shapes ) ).Text );
            }
            else if ( expectedText is not null )
            {
                Assert.Equal( expectedText, Assert.IsType<TextShape>( Assert.Single( controller.State.Scene.Shapes ) ).Text );
            }

            Assert.Null( app.Showing.Overlay );
            ShutdownWait.For( app.Settings.Work, TimeSpan.FromSeconds( CompletionTimeoutSeconds ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void BeginSelectedEditorText( InteractionController controller )
    {
        controller.Execute( CommandNames.EnterTextMode );
        controller.Handle( new PointerButton( 0, new( 200, 400 ), MouseButton.Left, true, Modifiers.None ) );
        controller.Handle( new PointerButton( 0, new( 200, 400 ), MouseButton.Left, false, Modifiers.None ) );
        controller.Handle( new TextCommit( 0, "keep this text", 0, 0 ) );
        controller.Handle( new KeyEvent( 0, KeyCode.A, "a", true, false, Modifiers.Ctrl ) );
    }

    private static void DrainPaste( ActiveApplication app, InteractionController controller, OwnerCompletionQueue<OwnerResult> queue, OperationSlot slot )
    {
        Assert.True( controller.State.Operations.IsBusy( slot ) );
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( CompletionTimeoutSeconds );
        while ( controller.State.Operations.IsBusy( slot ) && DateTime.UtcNow < deadline )
        {
            queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
            queue.Drain( app.Handle );
        }

        Assert.False( controller.State.Operations.IsBusy( slot ) );
    }
}
