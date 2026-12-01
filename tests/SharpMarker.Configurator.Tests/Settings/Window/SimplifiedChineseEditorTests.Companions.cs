using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SimplifiedChineseEditorTests
{
    [AvaloniaFact]
    [Trait( "Category", "Linux" )]
    public async Task AboutShowsChineseCopyFeedbackAndKeepsVersionAndCommitVerbatim( )
    {
        var revision = new string( 'a', BuildInfo.RevisionLength );
        var copied = "";
        var window = new AboutWindow( BuildInfo.Parse( "1.2.3+" + revision ), value =>
        {
            copied = value;

            return Task.CompletedTask;
        }, TimeSpan.FromSeconds( 5 ), Text( ) );
        window.Show( );
        try
        {
            Assert.Equal( "关于 Wayscriber", window.Title );
            Assert.Contains( "Wayland 屏幕标注", SelectedTextAssertions.Labels( window ) );
            var button = AboutWindowTests.Find<Button>( window, AboutNames.CopyDetails );
            AboutWindowTests.Click( button );
            await PresetsTestHost.UntilAsync( ( ) => copied.Length > 0 );
            Assert.Equal( $"Wayscriber\n版本：1.2.3\n提交：{revision}", copied );
            Assert.Contains( "已复制 ✓", SelectedTextAssertions.Labels( window ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PickersUseChineseTitlesFiltersAndRefusalsWhileSelectedPathsRemainVerbatim( bool session )
    {
        var app = new PickerApp( new PickerOwner( ), session, Text( ) );
        var window = app.CreateWindow( );
        Assert.Equal( session ? "Wayscriber 会话选择器" : "Wayscriber PNG 选择器", window.Title );
        foreach ( var state in new[] { "selected", "remote", "multiple" } )
        {
            var provider = DispatchProxy.Create<IStorageProvider, PickerLanguageTests.SelectedStorage>( );
            var storage = ( PickerLanguageTests.SelectedStorage ) provider;
            storage.State = state;
            var result = await Choose( app, provider );
            using var parsed = JsonDocument.Parse( result );
            var message = parsed.RootElement;
            var options = Assert.IsType<FilePickerOpenOptions>( storage.Options );
            Assert.Equal( session ? "打开 Wayscriber 会话" : "选择图像", options.Title );
            Assert.Equal( session ? "Wayscriber 会话" : "PNG 和 JPEG 图像", Assert.Single( options.FileTypeFilter! ).Name );
            if ( state == "selected" )
            {
                Assert.Equal( "selected", message.GetProperty( "event" ).GetString( ) );
                Assert.Equal( "/saved/sample.png", message.GetProperty( "path" ).GetString( ) );
            }
            else
            {
                Assert.Equal( "failed", message.GetProperty( "event" ).GetString( ) );
                Assert.Equal( state == "remote" ? "所选文件不是本地文件" : "请选择一个本地文件", message.GetProperty( "reason" ).GetString( ) );
            }
        }
    }

    private static async Task<string> Choose( PickerApp app, IStorageProvider provider )
    {
        var original = Console.Out;
        using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
        try
        {
            Console.SetOut( output );
            await app.ChooseAsync( provider );
        }
        finally
        {
            Console.SetOut( original );
        }

        return output.ToString( ).Split( '\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries )[^1];
    }
}
