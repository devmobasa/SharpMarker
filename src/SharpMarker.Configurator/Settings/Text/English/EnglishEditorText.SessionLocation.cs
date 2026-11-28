using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText
{
    public override string WindowsSessionLocationHelp => string.Format( CultureInfo.InvariantCulture,
        _changesTransform( "Choose a drawing file on a local NTFS drive. Leave this blank to use the profile default. Restart {0} to apply." ),
        BuildInfo.ProductName );

    public override string WindowsSessionLocationUnavailable =>
        _changesTransform( "Choose a full .wayscriber file path in an existing local folder." );

    public override string WindowsSessionLocation( string path ) =>
        string.Format( CultureInfo.InvariantCulture, _changesTransform( "Default drawing after restart · {0}" ), path );
}
