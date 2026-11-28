namespace SharpMarker.Config.Tests;

public sealed class ConfigurationErrorWordsTests
{
    [Theory]
    [InlineData( SettingsError.NotFound, "file not found" )]
    [InlineData( SettingsError.InvalidJson, "not valid JSON" )]
    [InlineData( SettingsError.UnsupportedSchema, "file version not supported" )]
    [InlineData( SettingsError.InvalidValue, "value not allowed" )]
    [InlineData( SettingsError.UnknownKey, "unknown setting" )]
    [InlineData( SettingsError.KeyAlias, "old setting name" )]
    [InlineData( SettingsError.DuplicateKey, "setting appears more than once" )]
    [InlineData( SettingsError.Conflict, "file changed elsewhere" )]
    [InlineData( SettingsError.Locked, "file in use by another instance" )]
    [InlineData( SettingsError.Io, "could not read or write the file" )]
    [InlineData( SettingsError.TooLarge, "file is too large" )]
    [InlineData( SettingsError.UnknownFont, "font not found" )]
    [InlineData( SettingsError.FontCatalogUnavailable, "could not list installed fonts" )]
    public void InterfaceErrorsUseWordsWhileDiagnosticsKeepTheirCodes( SettingsError error, string words )
    {
        var text = new EnglishConfigurationNoticesText( );
        var issue = new ConfigIssue( "/private/config.json", error, null );
        Assert.Equal( words, text.Error( error ) );
        Assert.Equal( "config.json: " + words, text.FileIssue( issue ) );
        var loaded = new ConfigLoadResult( new( ), "/private/config.json", "/private/config.json", [issue] );
        Assert.Equal( "config.json: " + error, loaded.FileError );
    }
}
