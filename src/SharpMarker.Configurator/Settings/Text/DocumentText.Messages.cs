using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class DocumentText
{
    public abstract string ConfigUnsupportedRead( string file );

    public abstract string ConfigUnsupportedWrite( string file );

    public abstract string ConfigReadFailed( string file );

    public abstract string ConfigWriteBlocked( string file );

    public abstract string StylesReadFailed( string error );

    public abstract string StylesWriteBlocked( string error );

    public abstract string SaveFailed( string error );

    public abstract string LoadedIssues( string issues );

    public abstract string Issue( string key, string error );

    public abstract string SlotCount( int count );
}

public sealed partial class EnglishDocumentText : DocumentText
{
    private string _configUnsupportedRead = "";

    private string _configUnsupportedWrite = "";

    private string _configReadFailed = "";

    private string _configWriteBlocked = "";

    private string _stylesReadFailed = "";

    private string _stylesWriteBlocked = "";

    private string _saveFailed = "";

    private string _loadedIssues = "";

    private string _issue = "";

    private string _slotCount = "";

    private void InitializeMessages( Func<string, string> transform )
    {
        _configUnsupportedRead = transform( "Cannot read {0} · use a compatible app version" );
        _configUnsupportedWrite = transform( "Cannot replace {0} with a newer schema; use a compatible app version" );
        _configReadFailed = transform( "Cannot read {0} · replace explicitly before saving" );
        _configWriteBlocked = transform( "Cannot save over {0} · choose Replace the broken file" );
        _stylesReadFailed = transform( "Cannot read the style library: {0} · replace explicitly before saving" );
        _stylesWriteBlocked = transform( "Cannot save over the unreadable style library: {0} · choose Replace the broken file" );
        _saveFailed = transform( "Save failed: {0} · edits retained" );
        _loadedIssues = transform( "Loaded with issues · {0}" );
        _issue = transform( "{0}: {1}" );
        _slotCount = transform( "A style library needs {0} preset slots." );
    }

    public override string ConfigUnsupportedRead( string file ) =>
        string.Format( CultureInfo.InvariantCulture, _configUnsupportedRead, file );

    public override string ConfigUnsupportedWrite( string file ) =>
        string.Format( CultureInfo.InvariantCulture, _configUnsupportedWrite, file );

    public override string ConfigReadFailed( string file ) =>
        string.Format( CultureInfo.InvariantCulture, _configReadFailed, file );

    public override string ConfigWriteBlocked( string file ) =>
        string.Format( CultureInfo.InvariantCulture, _configWriteBlocked, file );

    public override string StylesReadFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _stylesReadFailed, error );

    public override string StylesWriteBlocked( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _stylesWriteBlocked, error );

    public override string SaveFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _saveFailed, error );

    public override string LoadedIssues( string issues ) =>
        string.Format( CultureInfo.InvariantCulture, _loadedIssues, issues );

    public override string Issue( string key, string error ) =>
        string.Format( CultureInfo.InvariantCulture, _issue, key, error );

    public override string SlotCount( int count ) =>
        string.Format( CultureInfo.InvariantCulture, _slotCount, count );
}
