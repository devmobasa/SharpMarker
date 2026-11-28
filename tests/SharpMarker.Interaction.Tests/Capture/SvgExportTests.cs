using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SvgExportTests
{
    [Theory]
    [InlineData( "export_svg_page", false, "Whiteboard - Page 1", "SVG · current page" )]
    [InlineData( "export_svg_board", true, "Whiteboard", "SVG · current board" )]
    public void SvgUsesTheSharedExportOperationWithPageScopeAndActivity( string command, bool numbered, string name, string activity )
    {
        var scenario = Scenario.Start( ).Command( CommandNames.ToggleWhiteboard )
            .Press( 400, 300 ).Move( 500, 350 ).Release( );
        var first = scenario.Scene.Id;
        scenario.Command( CommandNames.NewScene ).Command( CommandNames.NewScene )
            .Press( 500, 300 ).Move( 600, 350 ).Release( )
            .Command( CommandNames.PreviousScene ).Command( CommandNames.PreviousScene )
            .Command( command );

        var request = Assert.Single( scenario.Effects.OfType<SaveSvg>( ) );
        Assert.Equal( numbered, request.NumberFiles );
        Assert.Equal( name, request.Name );
        Assert.Same( scenario.Session, request.Snapshot );
        Assert.Equal( first, request.Pages[0].Scene );
        Assert.Equal( numbered ? 2 : 1, request.Pages.Length );
        Assert.All( request.Pages, page => Assert.Equal( scenario.App.State.Viewport.Size, page.View.Size ) );
        Assert.Equal( activity, scenario.App.State.Operations.History[0].Name );

        scenario.App.Handle( new OperationProgress( 0, request.Operation, 1, request.Pages.Length ) );
        Assert.Equal( 1, scenario.App.State.Operations.History[0].Done );
        scenario.Key( TestKeys.Escape );
        Assert.Contains( scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
        scenario.Effects.Clear( );
        scenario.Complete( request, new OperationMessage( "Saved SVG", Exit: true ) );
        Assert.DoesNotContain( scenario.Effects, effect => effect is Exit );
    }

    [Theory]
    [InlineData( "export_svg_page", "Nothing on this page to export" )]
    [InlineData( "export_svg_board", "Nothing on this board to export" )]
    public void BlankPagesAreRefused( string command, string reason )
    {
        var scenario = Scenario.Start( ).Command( command );

        Assert.Empty( scenario.Effects.OfType<SaveSvg>( ) );
        Assert.Equal( reason, scenario.App.Availability( command ).Text );
    }

    [Fact]
    public void SvgRespectsDisabledCaptureAndHasItsOwnTranslatedRefusal( )
    {
        var scenario = Scenario.Start( new AppConfig { Capture = new( ) { Enabled = false } } )
            .Press( 400, 300 ).Move( 500, 350 ).Release( );

        Assert.Equal( "SVG export is disabled in config.", scenario.App.Availability( "export_svg_page" ).Text );
    }
}
