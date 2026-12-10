using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal static class ProfileChoiceField
{
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        List<StylePreviewImage> lifetime )
    {
        var choices = new VisualChoices( context, text.Choices, EnumChoices.SerializedTokens( typeof( ColorProfile ) ), Preview, lifetime );

        return choices.Parts( context, text.Choices, ( ) => StylePreviewRenderer.ProfileSceneKey( draft( ).Drawing ) );

        StylePreviewImage Preview( string name, string token )
        {
            var id = RenderProfileNames.Id( Enum.Parse<ColorProfile>( token, ignoreCase: true ) );

            return new( name, ( width, height, scale ) => renderer( ).RenderProfile( id, draft( ), width, height, scale, text.Previews ), _ => { } );
        }
    }
}
