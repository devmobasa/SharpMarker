using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private FieldParts StatusBarSetting( FieldContext context )
    {
        if ( context.Key is StatusBarNames.FontFamilyKey or ZoomPillNames.FontFamilyKey )
        {
            return FontFamilyField( context );
        }

        if ( context.Key == ZoomPillNames.PositionKey )
        {
            return Place( context, ScreenChrome.ZoomPill, PickerPlaces.Corners );
        }

        if ( context.Key == StatusBarNames.PositionKey )
        {
            return Place( context, ScreenChrome.StatusBar, PickerPlaces.Corners );
        }

        if ( context.Key is StatusBarNames.BackgroundKey or StatusBarNames.TextKey or ZoomPillNames.BackgroundKey or ZoomPillNames.TextKey )
        {
            return ChromeStyleFields.OptionalColour( context, _text );
        }

        if ( context.Type == typeof( float ) )
        {
            return ChromeStyleFields.StyleNumber( context, _text );
        }

        var control = Field( context.Section, context.Key, context.Value, context.Type, context.Unit );

        return new( control, control );
    }
}
