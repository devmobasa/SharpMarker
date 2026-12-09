using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( false, "Click a number to add a note or change its order. N adds a note.", "Select a mark and press F8 to add a note." )]
    [InlineData( true, "点击编号可添加备注或调整顺序。按 N 添加备注。", "选中标记后，按 F8 添加备注。" )]
    public void TheCardFollowsTheNoteBindingAndTheLiveNumbersSetting( bool chinese, string initial, string hidden )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: text );
        Open( s, QuestionTarget.Screen );
        var config = s.App.State.Config;
        var rebound = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.InputQuestionMarkNote ), ["F8"] ) };

        AssertQuestionHint( s, initial, text.Capture.QuestionInstructions );

        s.App.ApplyConfiguration( rebound );

        AssertQuestionHint( s, initial.Replace( "N", "F8", StringComparison.Ordinal ), text.Capture.QuestionInstructions );

        s.App.ApplyConfiguration( rebound with { Daemon = rebound.Daemon with { ShowQuestionMarkNumbers = false } } );

        AssertQuestionHint( s, hidden, text.Capture.QuestionInstructions );
    }

    [Theory]
    [InlineData( true, "Click a number to add a note or change its order." )]
    [InlineData( false, "Select a mark and choose Add or edit mark note… in the command palette." )]
    public void TheCardOffersAnAvailableActionWhenTheNoteKeyIsUnbound( bool showNumbers, string hint )
    {
        var config = new AppConfig { Daemon = new( ) { ShowQuestionMarkNumbers = showNumbers } };
        config = config with { Keybindings = config.Keybindings.Add( new( CommandIds.InputQuestionMarkNote ), [] ) };
        var s = Scenario.Start( config );

        Open( s, QuestionTarget.Screen );

        AssertQuestionHint( s, hint, UiText.English.Capture.QuestionInstructions );
    }

    private static void AssertQuestionHint( Scenario s, string text, string instructions )
    {
        var nodes = s.App.Build( );
        var guidance = Assert.Single( nodes, node => node.Key.Owner == "recoveries:mark-hint" );
        var instruction = Assert.Single( nodes, node => node.Payload is WidgetVisual visual && visual.Label == instructions );

        Assert.Equal( text, Assert.IsType<WidgetVisual>( guidance.Payload ).Label );
        Assert.True( guidance.Bounds.Top >= instruction.Bounds.Bottom );
    }
}
