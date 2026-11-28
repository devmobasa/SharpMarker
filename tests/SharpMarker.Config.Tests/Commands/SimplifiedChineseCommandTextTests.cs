using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SimplifiedChineseCommandTextTests
{
    [Fact]
    public void CaptionsCoverExactlyTheCanonicalCommandsAndTranslateEveryDisplayField( )
    {
        var english = EnglishCommandText.Instance.Entries;
        var chinese = new SimplifiedChineseCommandText( ).Entries;
        Assert.Equal( english.Keys.OrderBy( id => id.Value ), chinese.Keys.OrderBy( id => id.Value ) );
        foreach ( var (id, source) in english )
        {
            var translated = chinese[id];
            Assert.False( string.IsNullOrWhiteSpace( translated.Label ), id.Value );
            Assert.False( string.IsNullOrWhiteSpace( translated.Category ), id.Value );
            Assert.NotEqual( source.Label, translated.Label );
            Assert.NotEqual( source.Category, translated.Category );

            // An absent English description has no prose to translate. No nonempty identical values are allowed.
            if ( source.Description.Length == 0 )
            {
                Assert.Empty( translated.Description );
            }
            else
            {
                Assert.False( string.IsNullOrWhiteSpace( translated.Description ), id.Value );
                Assert.NotEqual( source.Description, translated.Description );
            }
        }
    }

    [Fact]
    public void PaletteKeywordsContainChineseAndCategoryCaptionsAreConsistentAndDistinct( )
    {
        var chinese = new SimplifiedChineseCommandText( ).Entries;
        foreach ( var command in CommandSpecifications.All.Where( command => command.Exposure.HasFlag( CommandVisibility.Palette ) ) )
        {
            var keywords = chinese[command.Id].Keywords;
            Assert.NotEqual( command.Keywords, keywords );
            Assert.Contains( keywords, character => character is >= '\u3400' and <= '\u9fff' );
        }

        var categories = CommandSpecifications.All.GroupBy( command => command.CategoryId ).ToArray( );
        var captions = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var group in categories )
        {
            var translated = group.Select( command => chinese[command.Id].Category ).Distinct( );
            Assert.True( captions.Add( Assert.Single( translated ) ), group.Key.ToString( ) );
        }
    }
}
