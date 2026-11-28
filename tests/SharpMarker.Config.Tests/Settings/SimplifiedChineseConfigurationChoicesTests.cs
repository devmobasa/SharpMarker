namespace SharpMarker.Config.Tests;

/// <summary>Shared choice captions cover every stable enum value without English fallbacks.</summary>
public sealed class SimplifiedChineseConfigurationChoicesTests
{
    [Fact]
    public void EveryEnumChoiceHasADistinctChineseCaptionAndNoStaleKeys( )
    {
        var english = new EnglishConfigurationChoicesText( );
        var chinese = new SimplifiedChineseConfigurationChoicesText( );
        AssertCaptions( Enum.GetValues<DragTool>( ), english.DragTools, chinese.DragTools );
        AssertCaptions( Enum.GetValues<ToolbarLayout>( ), english.ToolbarLayouts, chinese.ToolbarLayouts );
    }

    private static void AssertCaptions<T>( T[] values, IReadOnlyDictionary<T, string> english, IReadOnlyDictionary<T, string> chinese ) where T : notnull
    {
        Assert.Equal( values.Order( ), chinese.Keys.Order( ) );
        Assert.Equal( english.Keys.Order( ), chinese.Keys.Order( ) );
        foreach ( var key in values )
        {
            // This area has no identical-value exceptions.
            Assert.NotEqual( english[key], chinese[key] );
            Assert.False( string.IsNullOrWhiteSpace( chinese[key] ) );
        }
    }
}
