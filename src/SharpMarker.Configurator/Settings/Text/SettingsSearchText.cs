using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class SettingsSearchText
{
    public abstract string Title { get; }

    public abstract string Hint { get; }

    public abstract string Empty( string query );

    public abstract string Summary( int results, int sections );

    public abstract string GroupTitle( string title, int count );

    public abstract string ResultName( string label, string section );
}

public sealed partial class EnglishSettingsSearchText : SettingsSearchText
{
    private readonly string _empty;

    private readonly string _oneResultOneSection;

    private readonly string _oneResultManySections;

    private readonly string _manyResultsOneSection;

    private readonly string _manyResultsManySections;

    private readonly string _groupTitle;

    private readonly string _resultName;

    public EnglishSettingsSearchText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Title = transform( "Search results" );
        Unbound = transform( "unbound" );
        TemplateCaption = transform( "Board template" );
        _chordSeparator = transform( ", " );
        _templateDescription = transform( "Board template · {0}" );
        _commandDescription = transform( "{0} · {1}" );
        _changedCommandDescription = transform( "{0} · {1} · default {2}" );
        Hint = transform( "Check the spelling, or try fewer or shorter words." );
        _empty = transform( "No settings match “{0}”." );
        _oneResultOneSection = transform( "{0} result in {1} section" );
        _oneResultManySections = transform( "{0} result in {1} sections" );
        _manyResultsOneSection = transform( "{0} results in {1} section" );
        _manyResultsManySections = transform( "{0} results in {1} sections" );
        _groupTitle = transform( "{0} · {1}" );
        _resultName = transform( "{0}, {1}" );
        AllResults = transform( "All results" );
        Scopes = transform( "Results by section" );
        BackToResults = transform( "Back to results" );
        BackHelp = transform( "Back to results (Alt+Left). Alt+Right opens the result again." );
        _oneScopeName = transform( "{0}, {1} result" );
        _manyScopeName = transform( "{0}, {1} results" );
        _oneScopeSummary = transform( "{0} · {1} result" );
        _manyScopeSummary = transform( "{0} · {1} results" );
    }

    public override string Title { get; }

    public override string Hint { get; }

    public override string Empty( string query ) => string.Format( CultureInfo.InvariantCulture, _empty, query );

    public override string Summary( int results, int sections )
    {
        if ( results == 0 )
        {
            return "";
        }

        var template = SelectSummary( results, sections );

        return string.Format( CultureInfo.InvariantCulture, template, results, sections );
    }

    private string SelectSummary( int results, int sections )
    {
        if ( results == 1 )
        {
            return sections == 1 ? _oneResultOneSection : _oneResultManySections;
        }

        return sections == 1 ? _manyResultsOneSection : _manyResultsManySections;
    }

    public override string GroupTitle( string title, int count ) => string.Format( CultureInfo.InvariantCulture, _groupTitle, title, count );

    public override string ResultName( string label, string section ) => string.Format( CultureInfo.InvariantCulture, _resultName, label, section );
}
