using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    public static IEnumerable<object[]> Restorations( ) => Interactions.Keys.SelectMany( state =>
        new[] { "undo", "redo", "undo_all", "redo_all", "paste", "session", "queued-paste", "queued-failure" }.Select( source =>
            new object[] { state, source } ) );

    [Theory]
    [MemberData( nameof( Restorations ) )]
    public void ReleasedInteractionsCannotOverwriteRestoredFamilies( string state, string source )
    {
        CaptureBackground? queued = null;
        StyleEditSession? previewEdit = null;
        var s = Prepare( state, Route.Set, undo: source is "undo" or "undo_all",
            beforeState: source.StartsWith( "queued-", StringComparison.Ordinal ) ? subject => queued = QueuePaste( subject ) : null,
            previewed: edit => previewEdit = edit );

        if ( queued is { } capture )
        {
            var deliversHere = s.Scene.Id == capture.Scene && s.App.State.Operations.IsBusy( OperationSlot.RedactionFreeze );
            s.Complete( capture,
                source == "queued-failure"
                    ? capture.Fail( "Forced capture failure" )
                    : OperationCompletion.Of( new FrozenCaptured( capture.Scene, new( new( new string( 'f', 64 ) ), true ), new byte[] { 1 } ) ) );

            if ( deliversHere )
            {
                // The tour's practice board opens as soon as the paste is on its page, and sets the page aside.
                var page = Assert.Single( s.App.PersistenceSnapshot.Document.Scenes, scene => scene.Id == capture.Scene );
                Assert.Contains( page.Shapes, shape => shape is TextShape { Text: "Queued portable paste", TextStyle.Family: "Monospace" } );
            }
        }
        else
        {
            Restore( s, source );
        }

        var published = s
            .Scene.Shapes.OfType<TextShape>( )
            .ToDictionary( shape => shape.Id, shape => shape.TextStyle.Family );

        var defaults = s.Session.Tools.Text.Family;
        ReleaseButtons( s );
        if ( s.App.Widgets.TypedShape is not null )
        {
            s
                .Send( new TextPreedit( 0, "", 0, 0 ) )
                .Key( TestKeys.Enter );
        }

        previewEdit?.Commit( );
        s.Advance( 200 );
        Assert.Equal( defaults, s.Session.Tools.Text.Family );
        foreach ( var (id, family) in published )
        {
            var shape = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes, shape => shape.Id == id ) );
            Assert.Equal( family, shape.TextStyle.Family );
        }
    }

    private static void ReleaseButtons( Scenario s )
    {
        foreach ( var button in new[] { MouseButton.Left, MouseButton.Middle, MouseButton.Right } )
        {
            if ( s.HeldButtons.HasFlag( ( PointerButtons ) (1 << ( int ) button) ) )
            {
                s.Release( button: button );
            }
        }
    }

    [Theory]
    [InlineData( "move" )]
    [InlineData( "property-preview" )]
    [InlineData( "crop-drag" )]
    public void RefusedPastePreservesTheUnfinishedInteraction( string state )
    {
        StyleEditSession? previewEdit = null;
        var s = Prepare( state, Route.Set,
            beforeState: subject =>
                subject.App.ApplyConfiguration( subject.App.State.Config with { Capture = subject.App.State.Config.Capture with { Enabled = false } } ),
            previewed: edit => previewEdit = edit );

        var session = s.Session;
        var capture = s.App.Router.Captured;
        var preview = s.App.State.HasPreview;
        var admission = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        Assert.True( admission.Accepted );
        s.Complete( admission.Id, OperationCompletion.Of<ShapeClipboardResult>( PortableRedactionPaste( s ) ) );
        Assert.Equal( "Desktop capture is disabled; use Black out or a board background", s.App.State.Notices.Text );
        Assert.Same( session, s.Session );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( preview, s.App.State.HasPreview );
        Assert.True( previewEdit?.IsActive ?? true );
    }

    private static CaptureBackground QueuePaste( Scenario s )
    {
        var admission = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        Assert.True( admission.Accepted );
        s.Complete( admission.Id, OperationCompletion.Of<ShapeClipboardResult>( PortableRedactionPaste( s ) ) );

        return Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    private static PastedShapes PortableRedactionPaste( Scenario s )
    {
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 1000, 750 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Text ),
            Text = "Queued portable paste",
            TextStyle = s.Session.Tools.Text with { Family = "Monospace" }
        };

        var blur = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 1000, 650 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Redaction ),
            Mode = RedactionMode.Blur,
            Area = new( RedactionAreaKind.Rectangle, new( 100, 60 ) )
        };

        return new( s.Scene.Id, [text, blur], [], "queued matrix" );
    }

    private static void Restore( Scenario s, string source )
    {
        if ( source == "paste" )
        {
            var admission = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
            if ( admission.Accepted )
            {
                var pasted = new TextShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 1000, 800 ), 0 ),
                    Style = s.Session.Tools.StyleFor( Tool.Text ),
                    Text = "Portable paste",
                    TextStyle = s.Session.Tools.Text with { Family = "Monospace" }
                };

                s.Complete( admission.Id, OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( s.Scene.Id, [pasted], [], "font-matrix" ) ) );
                Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: "Portable paste", TextStyle.Family: "Monospace" } );
            }

            return;
        }

        if ( source == "session" )
        {
            var admission = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
            if ( admission.Accepted )
            {
                var next = Seed( "idle" );
                var text = ( TextShape ) next.Document.Active.Shapes[0];
                next = next with
                {
                    Document = next.Document with
                    {
                        Scenes = [next.Document.Active with { Shapes = [text with { TextStyle = text.TextStyle with { Family = "Monospace" } }] }]
                    },
                    Tools = next.Tools with { Text = next.Tools.Text with { Family = "Monospace" } }
                };

                s.Complete( admission.Id, OperationCompletion.Of( new SessionFileResolved( next, true, true, "Opened portable session" ) ) );
            }

            return;
        }

        s.Command( source );
    }
}
