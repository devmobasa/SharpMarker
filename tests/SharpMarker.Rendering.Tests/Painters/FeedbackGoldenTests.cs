using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "Linux" )]
public sealed class FeedbackGoldenTests
{
    [Theory]
    [InlineData( "activity", 1 )]
    [InlineData( "activity", 2 )]
    [InlineData( "activity-empty", 1 )]
    [InlineData( "activity-empty", 2 )]
    [InlineData( "activity-segment", 1 )]
    [InlineData( "activity-segment", 2 )]
    [InlineData( "captioned-picker", 1 )]
    [InlineData( "captioned-picker", 2 )]
    public void FeedbackHasStablePixelsAtBothOutputScales( string state, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var session = Session.Create( );
        session = session with
        {
            Document = session.Document with { Scenes = [session.Document.Active with { Shapes = [ComposerTests.Box( 200, 230 )] }] }
        };

        var app = new InteractionController( new( ), new ManualTimeProvider( ), text, new( LocalNames.Width, LocalNames.Height ), session );
        Arrange( app, state );
        var nodes = app.Build( );
        if ( state == "captioned-picker" )
        {
            Assert.Equal( "Pen colour", Assert.IsType<ColorPickerVisual>( nodes.Single( node => node.Key.Owner == "picker" ).Payload ).Labels.Title );
        }
        else if ( state == "activity-segment" )
        {
            var status = Assert.IsType<StatusVisual>( nodes.Single( node => node.Key.Owner == TestNodeNames.Status ).Payload );
            Assert.Contains( status.Segments, segment => segment.Action == StatusAction.Activity );
        }
        else
        {
            Assert.Contains( nodes, node => node.Key.Owner == "activity" );
        }

        using var target = new SKBitmap( LocalNames.Width * scale, LocalNames.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( target, nodes, app.State.Viewport, scale );
        GoldenTests.Compare( state + "-" + scale + ".png", target );
    }

    private static void Arrange( InteractionController app, string state )
    {
        if ( state == "captioned-picker" )
        {
            app.OpenColorPicker( );

            return;
        }

        if ( state != "activity-empty" )
        {
            var save = Assert.Single( app.Execute( CommandNames.SaveCanvasPng ).Effects.OfType<ExportCanvas>( ) );
            app.Handle( new Completed( 0, save.Operation, OperationCompletion.Of( new OperationMessage( "Saved image", SavedPath: "/tmp/drawing.png" ) ) ) );
            var pdf = Assert.Single( app.Execute( CommandNames.SaveAllScenesPdf ).Effects.OfType<SavePdf>( ) );
            app.Handle( new Completed( 0, pdf.Operation, OperationCompletion<OperationMessage>.Failed( "The folder is read-only" ) ) );
            var scan = app.State.Operations.Admit( OperationSlot.TextRecognition, app.UiText.Operations );
            app.Handle( new OperationProgress( 0, scan.Id, 3, 12 ) );
        }

        if ( state != "activity-segment" )
        {
            app.Execute( CommandNames.ShowActivity );
        }
    }
}

file static class LocalNames
{
    internal const int Width = 1280;

    internal const int Height = 900;
}
