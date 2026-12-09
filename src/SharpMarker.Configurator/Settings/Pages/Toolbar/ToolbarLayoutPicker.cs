using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal static class ToolbarLayoutPicker
{
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        List<StylePreviewImage> lifetime )
    {
        var tokens = ToolbarConfig.GridLayouts.Select( layout => layout.ToString( ) );
        var choices = new VisualChoices( context, text.Choices, tokens, Preview, lifetime );

        return choices.Parts( context, text.Choices, ( ) => (draft( ).Toolbar, draft( ).Ui) );

        StylePreviewImage Preview( string name, string token )
        {
            var layout = Enum.Parse<ToolbarLayout>( token );

            return new( name, ( width, height, scale ) => renderer( ).RenderToolbarLayout( draft( ), layout, width, height, scale ), _ => { } );
        }
    }
}
