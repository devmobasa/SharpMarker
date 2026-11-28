using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class ControlsText
{
    public abstract string CopySettingKey { get; }

    public abstract string DefaultCaption( string value );

    public abstract string ResetDefault( string value );
}
