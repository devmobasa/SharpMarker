using System.Runtime.CompilerServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsCanonicalSearchTests
{
    [Theory]
    [MemberData( nameof( EnglishGoldenQueries ) )]
    [InlineData( "" )]
    [InlineData( "visible items" )]
    [InlineData( "slot" )]
    [InlineData( "quick colours" )]
    [InlineData( "palette" )]
    [InlineData( "nothing saved" )]
    [InlineData( "board template" )]
    [InlineData( "unnamed template" )]
    [InlineData( "preset pen" )]
    [InlineData( "slot pen" )]
    [InlineData( "width" )]
    [InlineData( "unbound" )]
    [InlineData( "profile" )]
    public void ChineseSearchPreservesEveryEnglishGoldenResultIdentity( string query )
    {
        var defaults = new AppConfig( );
        var config = defaults with
        {
            Boards = defaults.Boards with { Templates = [new( ) { Id = "custom", Name = "" }] },
            Keybindings = defaults.Keybindings.SetItem( new CommandId( CommandIds.ToolPen ), [] )
        };
        var chinese = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        AssertPreservesEnglish( defaults, StyleLibrary.BuiltIns, query, chinese );

        var settings = ToolSettings.Create( );
        var style = settings.Styles[Tool.Pen];
        var library = StyleLibrary.BuiltIns with
        {
            Presets = [new( Guid.Empty, "我的预设", Tool.Pen, style, settings.Text )],
            Slots = StyleLibrary.BuiltIns.Slots.SetItem( 0, new( Tool.Pen, style, settings.Text ) )
        };
        AssertPreservesEnglish( config, library, query, chinese );
        if ( query.Length > 0 )
        {
            Assert.NotEmpty( Identities( config, library, query, ConfiguratorText.English ) );
        }
    }

    private static void AssertPreservesEnglish( AppConfig config, StyleLibrary library, string query, ConfiguratorText chinese )
    {
        var english = Identities( config, library, query, ConfiguratorText.English );
        var translated = Identities( config, library, query, chinese );
        Assert.True( english.IsSubsetOf( translated ), $"{query}: missing {string.Join( ", ", english.Except( translated ) )}" );
    }

    private static HashSet<(string Section, SearchKind Kind, string Key)> Identities(
        AppConfig config, StyleLibrary library, string query, ConfiguratorText text ) =>
        SettingsSearch.Find( config, query, text, library )
            .SelectMany( group => group.Results )
            .Select( result => (result.Section, result.Kind, result.Key) )
            .ToHashSet( );

    public static IEnumerable<object[]> EnglishGoldenQueries( ) => File.ReadLines( GoldenPath( ) )
        .Where( line => line.StartsWith( LocalNames.SearchPrefix, StringComparison.Ordinal ) )
        .Select( line => line[LocalNames.SearchPrefix.Length..line.IndexOf( LocalNames.ColumnSeparator, StringComparison.Ordinal )] )
        .Distinct( StringComparer.Ordinal )
        .Select( query => new object[] { query } );

    private static string GoldenPath( [CallerFilePath] string source = "" ) =>
        Path.Combine( Path.GetDirectoryName( source )!, LocalNames.GoldenRelativePath );

    private static class LocalNames
    {
        internal const string SearchPrefix = "Search ";

        internal const string ColumnSeparator = " | ";

        internal const string GoldenRelativePath = "../../Text/SettingsEnglishGoldenTests.verified.txt";
    }
}
