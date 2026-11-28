using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragHelpTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void HelpExplainsRestylingWithModifiersHeldInBothLanguages( bool chinese, bool quick )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( size: new( 1600, 2400 ), uiText: text );
        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        if ( !quick )
        {
            s.Text( chinese ? "绘制形状时" : "Shape drag" );
        }

        var rows = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( );
        var caption = chinese ? "绘制形状时" : "Shape drag";
        var action = ExpectedAction( chinese );
        Assert.Contains( rows, row => row.Label == caption && row.Detail?.EndsWith( action, StringComparison.Ordinal ) == true );
    }

    private static string ExpectedAction( bool chinese )
    {
        if ( chinese )
        {
            return "启用时Ctrl/Shift+颜色键、+/-替代默认；自定键优先";
        }

        return "Ctrl/Shift colours, +/- replace defaults when on; your chords keep their commands.";
    }
}
