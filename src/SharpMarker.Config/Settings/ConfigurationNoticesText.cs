using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Config;

/// <summary>Display formatting for structured configuration issues; diagnostic FileError formatting remains invariant English.</summary>
public abstract class ConfigurationNoticesText
{
    public abstract string FontCatalogueUnavailable( string reason );

    public abstract string NoInstalledFonts { get; }

    public abstract string SharedStateDirectory( string path );

    public abstract IReadOnlyDictionary<SettingsError, string> Errors { get; }

    /// <summary>Why the file at the path cannot be used, with its name; a symbolic link gets a sentence of its own.</summary>
    public string FileIssue( ConfigIssue issue )
    {
        ArgumentNullException.ThrowIfNull( issue );
        var file = Path.GetFileName( issue.Path );

        return issue.Error == SettingsError.SymbolicLink ? SymbolicLink( file ) : FileIssue( file, Errors[issue.Error] );
    }

    public abstract string SymbolicLink( string file );

    protected abstract string FileIssue( string file, string error );

    public string Error( SettingsError? error ) => error is { } kind ? Errors[kind] : "";
}

public sealed class EnglishConfigurationNoticesText : ConfigurationNoticesText
{
    private readonly string _fontCatalogueUnavailable;

    private readonly string _sharedStateDirectory;

    private readonly string _fileIssue;

    private readonly string _symbolicLink;

    public EnglishConfigurationNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _sharedStateDirectory = transform( "State folder resolves to a shared directory; its permissions were left unchanged: {0}" );
        _fileIssue = transform( "{0}: {1}" );
        _symbolicLink = transform( "{0} is a symbolic link, which Wayscriber does not follow" );
        _fontCatalogueUnavailable = transform( "Font catalogue unavailable; using generic font fallbacks. {0}" );
        NoInstalledFonts = transform( "No installed fonts were found; using generic font fallbacks." );
        Errors = new Dictionary<SettingsError, string>
        {
            [SettingsError.NotFound] = transform( "file not found" ),
            [SettingsError.InvalidJson] = transform( "not valid JSON" ),
            [SettingsError.UnsupportedSchema] = transform( "file version not supported" ),
            [SettingsError.InvalidValue] = transform( "value not allowed" ),
            [SettingsError.UnknownKey] = transform( "unknown setting" ),
            [SettingsError.KeyAlias] = transform( "old setting name" ),
            [SettingsError.DuplicateKey] = transform( "setting appears more than once" ),
            [SettingsError.Conflict] = transform( "file changed elsewhere" ),
            [SettingsError.Locked] = transform( "file in use by another instance" ),
            [SettingsError.Io] = transform( "could not read or write the file" ),
            [SettingsError.TooLarge] = transform( "file is too large" ),
            [SettingsError.UnknownFont] = transform( "font not found" ),
            [SettingsError.FontCatalogUnavailable] = transform( "could not list installed fonts" ),
            [SettingsError.SymbolicLink] = transform( "file is a symbolic link, which Wayscriber does not follow" )
        }.ToFrozenDictionary( );
    }

    public override string NoInstalledFonts { get; }

    public override string FontCatalogueUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _fontCatalogueUnavailable, reason );

    public override IReadOnlyDictionary<SettingsError, string> Errors { get; }

    public override string SharedStateDirectory( string path ) => string.Format( CultureInfo.InvariantCulture, _sharedStateDirectory, path );

    public override string SymbolicLink( string file ) => string.Format( CultureInfo.InvariantCulture, _symbolicLink, file );

    protected override string FileIssue( string file, string error ) => string.Format( CultureInfo.InvariantCulture, _fileIssue, file, error );
}
