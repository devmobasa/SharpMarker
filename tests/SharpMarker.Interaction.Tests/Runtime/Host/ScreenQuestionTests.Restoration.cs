using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AQuestionRestoresPassthroughAndTheToolAndPointerItWillReturnTo( bool sticky )
    {
        var config = new AppConfig { Passthrough = new( ) { DrawTool = PassthroughDrawTool.Pen } };
        var s = Scenario.Start( config );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.TogglePassthrough );

        if ( sticky )
        {
            s.Command( CommandNames.PassthroughDrawToggle );
        }

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.True( s.App.Passthrough );
        Assert.Equal( !sticky, s.App.PassingThrough );

        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterLineMode ).Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.IsType<QuestionResult.Cancel>( question.Result );
        Assert.True( s.App.Passthrough );
        Assert.Equal( !sticky, s.App.PassingThrough );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
    }
}
