using System.Globalization;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class SelectedFormattingTests
{
    [Fact]
    public void ResetQuestionUsesTheSelectedListSeparator( )
    {
        var text = TransformedText.Of( KeybindingsText.English, TranslateSeparator );
        Assert.Equal( "Reset 2 shortcuts? This takes F、G from other commands.", text.ResetQuestion( 2, ["F", "G"] ) );
    }

    [AvaloniaFact]
    public async Task UnknownToolbarItemsUseTheSelectedListSeparator( )
    {
        var text = ConfiguratorTestText.Pseudo( ) with { Controls = TransformedText.Of( ControlsText.English, TranslateSeparator ) };
        await SettingsWindowTests.WithText( text, ( window, document, _ ) =>
        {
            document.Update( config => config with { Toolbar = config.Toolbar with { ItemOrder = ["future_one", "future_two"] } } );
            window.Rebuild( );
            window.UpdateLayout( );
            var captions = window
                .GetVisualDescendants( )
                .OfType<TextBlock>( );
            Assert.Contains( captions, block =>
                block.Text == "[!! Kept in the file, though no toolbar item has them: future_one、future_two !!]" );

            return Task.CompletedTask;
        }, section: SettingsCatalogNames.Toolbar );
    }

    [Fact]
    public void DisplayConstructorsRequireTheirCultureAndTextArguments( )
    {
        var constructors = typeof( EditorWindow ).Assembly
            .GetTypes( )
            .SelectMany( type => type.GetConstructors( BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance ) );
        var optional = constructors
            .SelectMany( constructor => constructor.GetParameters( ) )
            .Where( parameter => parameter.IsOptional && IsPresentationArgument( parameter.ParameterType ) )
            .Select( parameter => parameter.Member.DeclaringType!.Name + "." + parameter.Name );
        Assert.Empty( optional );
    }

    private static bool IsPresentationArgument( Type type ) => type == typeof( CultureInfo ) ||
        type == typeof( ConfiguratorText ) || type.IsSubclassOf( typeof( ConfiguratorText ) ) ||
        type.Namespace == typeof( ConfiguratorText ).Namespace && type.Name.EndsWith( "Text", StringComparison.Ordinal );

    private static string TranslateSeparator( string value ) => value == ", " ? "、" : value;
}
