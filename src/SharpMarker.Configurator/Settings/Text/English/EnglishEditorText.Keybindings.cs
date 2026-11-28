using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText : EditorText
{
    public override string WindowsShortcutScope => string.Format( CultureInfo.InvariantCulture,
        _changesTransform( "Canvas shortcuts need focus. Set Windows-wide shortcuts in the {0} controls window." ), BuildInfo.ProductName );
}
