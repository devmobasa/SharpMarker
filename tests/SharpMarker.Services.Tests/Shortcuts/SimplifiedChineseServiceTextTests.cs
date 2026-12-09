using SharpMarker.Services.Images;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class SimplifiedChineseServiceTextTests
{
    [Fact]
    public void PortalDescriptionsCoverExactlyTheEnglishKeysWithoutIdenticalValues( )
    {
        var english = new EnglishServiceText( );
        var chinese = new SimplifiedChineseServiceText( );
        Assert.Equal( english.Shortcuts.Keys.Order( ), chinese.Shortcuts.Keys.Order( ) );
        foreach ( var (key, source) in english.Shortcuts )
        {
            Assert.False( string.IsNullOrWhiteSpace( chinese.Shortcuts[key] ), key );
            Assert.NotEqual( source, chinese.Shortcuts[key] );
        }

        Assert.Equal( "Wayscriber 无法启动", chinese.StartupFailureTitle );
        Assert.NotEqual( english.StartupFailureTitle, chinese.StartupFailureTitle );
        Assert.Equal( "穿透时按住绘制", chinese.Shortcuts["draw-hold"] );
        Assert.Equal( "穿透时轻按切换绘制，按住临时绘制", chinese.Shortcuts["draw-toggle"] );
        Assert.IsType<SimplifiedChineseFileChooserText>( chinese.FileChoosers );
    }

    [Fact]
    public void FileChooserTranslatesEveryCaptionWithoutIdenticalValues( )
    {
        var english = new EnglishFileChooserText( );
        var chinese = new SimplifiedChineseFileChooserText( );
        foreach ( var property in typeof( FileChooserText ).GetProperties( ) )
        {
            var translated = Assert.IsType<string>( property.GetValue( chinese ) );
            Assert.False( string.IsNullOrWhiteSpace( translated ), property.Name );
            Assert.NotEqual( property.GetValue( english ), translated );
        }

        Assert.Equal( "PNG 和 JPEG 图像", chinese.ImageFilter );
        Assert.Equal( "打开 Wayscriber 会话", chinese.OpenSession );
        Assert.Equal( "Wayscriber 会话", chinese.SessionFilter );
    }
}
