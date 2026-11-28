using System.Globalization;

namespace SharpMarker.Configurator;

public sealed partial class EnglishControlsText : ControlsText
{
    private string _resetDefault = "";

    private string _copySettingKey = "";

    private string _defaultCaption = "";

    public override string CopySettingKey => _copySettingKey;

    private void InitializeRowMenu( Func<string, string> transform )
    {
        _copySettingKey = transform( "Copy setting key" );
        _resetDefault = transform( "Reset to default ({0})" );
        _defaultCaption = transform( "default {0}" );
    }

    public override string DefaultCaption( string value ) => string.Format( CultureInfo.InvariantCulture, _defaultCaption, value );

    public override string ResetDefault( string value ) => string.Format( CultureInfo.InvariantCulture, _resetDefault, value );
}
