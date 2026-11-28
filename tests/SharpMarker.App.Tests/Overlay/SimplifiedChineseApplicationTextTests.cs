using System.Reflection;
using SharpMarker.Services.Tray;

namespace SharpMarker.App.Tests;

public sealed class SimplifiedChineseApplicationTextTests
{
    [Fact]
    public void TrayTranslatesEveryLabelAndStateWithoutIdenticalValues( )
    {
        var english = new EnglishTrayText( );
        var chinese = new SimplifiedChineseTrayText( );
        var labels = typeof( TrayText )
            .GetProperties( BindingFlags.Instance | BindingFlags.NonPublic )
            .Where( property => property.PropertyType == typeof( string ) );
        foreach ( var property in labels )
        {
            var translated = Assert.IsType<string>( property.GetValue( chinese ) );
            Assert.False( string.IsNullOrWhiteSpace( translated ), property.Name );
            Assert.NotEqual( property.GetValue( english ), translated );
        }

        AssertTranslatedTable( english.States, chinese.States );
        foreach ( var state in english.States.Keys )
        {
            var description = chinese.Description( state, "Research Board", 2, 12, "Page 7" );
            Assert.NotEqual( english.Description( state, "Research Board", 2, 12, "Page 7" ), description );
            Assert.Contains( "Research Board", description, StringComparison.Ordinal );
            Assert.Contains( "Page 7", description, StringComparison.Ordinal );
            Assert.Contains( "页面 2/12", description, StringComparison.Ordinal );
        }

        Assert.Equal( "已冻结 · Research Board · 页面 2/12 · Page 7", chinese.Description( TrayIconState.Frozen, "Research Board", 2, 12, "Page 7" ) );
    }

    [Fact]
    public void SettingsWriteNamesCoverTheEnglishKeysWithoutIdenticalValues( )
    {
        AssertTranslatedTable( new EnglishSettingsWriteText( ).Names, new SimplifiedChineseSettingsWriteText( ).Names );
    }

    [Fact]
    public void SessionFailuresCoverEveryEnglishErrorWithoutIdenticalValues( )
    {
        var english = new EnglishSessionFailureText( );
        var chinese = new SimplifiedChineseSessionFailureText( );
        AssertTranslatedTable( english.LoadErrors, chinese.LoadErrors );
        AssertTranslatedTable( english.SaveErrors, chinese.SaveErrors );
        AssertTranslatedTable( english.OperationErrors, chinese.OperationErrors );

        // The storage ceiling and its external unit survive translation, without baking the current limit into setup.
        var load = english.LoadErrors[Services.Persistence.LoadError.TooLarge];
        var limit = load.Split( ' ' ).Single( word => long.TryParse( word, out _ ) );
        Assert.Contains( " " + limit + " MiB", chinese.LoadErrors[Services.Persistence.LoadError.TooLarge], StringComparison.Ordinal );
        Assert.Contains( " " + limit + " MiB", chinese.SaveErrors[Services.Persistence.SaveError.TooLarge], StringComparison.Ordinal );
    }

    private static void AssertTranslatedTable<TKey>( IReadOnlyDictionary<TKey, string> english, IReadOnlyDictionary<TKey, string> chinese )
        where TKey : notnull
    {
        Assert.Equal( english.Keys.Order( ), chinese.Keys.Order( ) );
        foreach ( var (key, source) in english )
        {
            var translated = chinese[key];
            Assert.False( string.IsNullOrWhiteSpace( translated ), key.ToString( ) );
            Assert.NotEqual( source, translated );
        }
    }
}
