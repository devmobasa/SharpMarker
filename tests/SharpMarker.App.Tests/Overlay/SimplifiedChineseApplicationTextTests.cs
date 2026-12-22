using System.Reflection;
using SharpMarker.TestSupport;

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

        var scenario = Scenario.Start( uiText: UiText.SimplifiedChinese );
        var hidden = new TrayMenuModel( ).Capture( scenario.App, false, chinese );
        var drawing = new TrayMenuModel( ).Capture( scenario.App, true, chinese );
        var board = scenario.Session.Document.ActiveBoard.Name;
        var page = scenario.Session.Document.Active.Name;
        var tool = UiText.SimplifiedChinese.Labels.Tools[SharpMarker.Domain.Tool.Pen];

        Assert.Equal( $"隐藏 · {board} · 页面 1/1 · {page}", hidden.Description );
        Assert.Equal( $"绘图 · {tool} · {board}", drawing.Description );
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
        AssertTranslatedTable( english.StorageCauses, chinese.StorageCauses );
        Assert.NotEqual( english.EditsLostTitle, chinese.EditsLostTitle );
        Assert.Equal( "Wayscriber closed but could not save a.wayscriber or a recovery copy: full", english.EditsLost( "a.wayscriber", "full" ) );
        Assert.Equal( "Wayscriber 已关闭，但无法保存 a.wayscriber 或恢复副本：full", chinese.EditsLost( "a.wayscriber", "full" ) );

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
