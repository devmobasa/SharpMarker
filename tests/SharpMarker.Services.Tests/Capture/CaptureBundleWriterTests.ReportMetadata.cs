using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed partial class CaptureBundleWriterTests
{
    [Fact]
    public void AProblemReportOmitsClippedTextAndClippedOrCoveredLabels( )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var session = Sample( );
        var shapes = session.Document.Active.Shapes;
        var note = Assert.IsType<TextShape>( shapes[1] ) with { Placement = new( new( 130, 75 ), 0 ), Text = "Visible\nSecret note" };
        var callout = Assert.IsType<CalloutShape>( shapes[2] ) with { Placement = new( new( 101, 60 ), 0 ) };
        var arrow = Assert.IsType<ArrowShape>( shapes[3] ) with { Placement = new( new( 155, 20 ), 0 ), Label = 8 };
        var cover = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 150, 10 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 50, 45 ) ),
            Style = session.Tools.StyleFor( Tool.Redaction )
        };
        var scene = session.Document.Active with { Shapes = [note, callout, arrow, cover] };
        var snapshot = session with { Document = session.Document with { Scenes = [scene] } };
        var view = new Viewport( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) };
        var details = new CaptureReportDetails( "debug info", "recent refusal" );

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Report a problem", desktop, snapshot, view, null, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details );

        var json = File.ReadAllText( bundle.Marks );
        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );
        using var manifest = JsonDocument.Parse( json );
        var marks = manifest.RootElement.GetProperty( "marks" );

        Assert.Equal( 4, marks.GetArrayLength( ) );
        Assert.False( marks[0].TryGetProperty( "text", out _ ) );
        Assert.False( marks[1].TryGetProperty( "callout", out _ ) );
        Assert.False( marks[2].TryGetProperty( "arrowLabel", out _ ) );
        Assert.DoesNotContain( "Secret", json );
        Assert.DoesNotContain( "Secret", summary );
        Assert.DoesNotContain( "(7)", summary );
    }
}
