using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class ShapeDragBindingHelpTests
{
    [AvaloniaFact]
    public async Task KeybindingsExplainsDefaultTakeoverAndExplicitChordsInBothLanguages( )
    {
        var rows = new StringBuilder( );
        foreach ( var chinese in new[] { false, true } )
        {
            var language = chinese ? UiLanguageNames.SimplifiedChinese : UiLanguageNames.English;
            var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
            var prefix = chinese ? "绘制形状时" : "During a shape drag";

            await SettingsWindowTests.WithText( text, async ( window, _, _ ) =>
            {
                var blocks = window
                    .GetVisualDescendants( )
                    .OfType<TextBlock>( );

                var hint = Assert.Single( blocks, block => block.Text?.StartsWith( prefix, StringComparison.Ordinal ) == true );
                Assert.True( hint.IsEffectivelyVisible );
                rows.AppendLine( $"{text.Language}\t{hint.Text}" );
                await Task.CompletedTask;
            }, section: ConfiguratorSections.Keybindings );
        }

        GoldenFile.AssertMatches( rows.ToString( ), nameof( ShapeDragBindingHelpTests ) );
    }
}
