using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class BackgroundText
{
    public abstract string FilesStatus( string service, string desktop );

    public abstract string ServiceStatus( string files, string enabled, string active );

    public abstract string ServiceUnavailable( string files, string error );

    public abstract string ActionStatus( string result, string status );
}

public sealed partial class EnglishBackgroundText : BackgroundText
{
    private string _filesStatus = "";

    private string _serviceStatus = "";

    private string _serviceUnavailable = "";

    private string _actionStatus = "";

    private void InitializeMessages( Func<string, string> transform )
    {
        _filesStatus = transform( "Service file: {0}\nDesktop entry: {1}" );
        _serviceStatus = transform( "{0}\nService enabled: {1}\nService active: {2}" );
        _serviceUnavailable = transform( "{0}\nService unavailable: {1}" );
        _actionStatus = transform( "{0}\n{1}" );
    }

    public override string FilesStatus( string service, string desktop ) =>
        string.Format( CultureInfo.InvariantCulture, _filesStatus, service, desktop );

    public override string ServiceStatus( string files, string enabled, string active ) =>
        string.Format( CultureInfo.InvariantCulture, _serviceStatus, files, enabled, active );

    public override string ServiceUnavailable( string files, string error ) =>
        string.Format( CultureInfo.InvariantCulture, _serviceUnavailable, files, error );

    public override string ActionStatus( string result, string status ) =>
        string.Format( CultureInfo.InvariantCulture, _actionStatus, result, status );
}
