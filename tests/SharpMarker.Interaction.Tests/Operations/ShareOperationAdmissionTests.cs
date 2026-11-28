using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShareOperationAdmissionTests
{

    [Fact]
    public void PropertiesRefuseDuringStrokeAndShareOperationsAreExclusive( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 300, 200 )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.NotNull( s.App.Router.Captured );
        s
            .Release( )
            .Command( CommandNames.SaveCanvasPng )
            .Command( CommandNames.CaptureFullScreen )
            .Command( CommandNames.ReviewCanvasPng );

        Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Empty( s.Effects.OfType<StartReviewPreparation>( ) );
    }

    [Theory]
    [InlineData( CommandNames.ReviewCanvasPng )]
    [InlineData( CommandNames.SaveCanvasPng )]
    [InlineData( CommandNames.CaptureClipboardRegion )]
    [InlineData( CommandNames.CaptureFileSelection )]
    public void ShareCommandsRefuseDuringAStrokeAndKeepTheStroke( string command )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 260, 230 );

        s.Effects.Clear( );
        s.Command( command );
        Assert.Empty( s.Effects );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }
}
