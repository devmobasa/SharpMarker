using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The headless input-method client shapes preedit without publishing it as saved field text.</summary>
public sealed class ChineseImeTests
{
    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task SettingsCompositionDisplaysAtTheCaretAndOnlyCommitUpdatesTheDocument( string language )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            var box = AboutWindowTests.Find<TextBox>( window, "profile_0_name" );
            box.BringIntoView( );
            window.UpdateLayout( );
            var point = box.TranslatePoint( new Point( box.Bounds.Width / 2, box.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            box.SelectAll( );
            window.KeyTextInput( "中文" );
            Assert.True( box.IsFocused );
            Assert.Equal( "中文", document.Config.RenderProfiles.Profiles[0].Name );
            var requested = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            box.RaiseEvent( requested );
            var client = Assert.IsAssignableFrom<TextInputMethodClient>( requested.Client );
            Assert.True( client.SupportsPreedit );
            var presenter = box.GetVisualDescendants( ).OfType<TextPresenter>( ).Single( );

            client.SetPreeditText( "zhong", 2 );
            window.UpdateLayout( );
            Assert.Equal( "中文zhong", DisplayedText( presenter ) );
            var first = client.CursorRectangle;
            client.SetPreeditText( "中", 1 );
            window.UpdateLayout( );
            Assert.Equal( "中文中", DisplayedText( presenter ) );
            Assert.NotEqual( first, client.CursorRectangle );
            Assert.Equal( "中文", document.Config.RenderProfiles.Profiles[0].Name );
            Assert.True( presenter.TextLayout.Width > 0 );
            AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
            using var frame = window.CaptureRenderedFrame( );
            Assert.NotNull( frame );

            client.SetPreeditText( "", 0 );
            window.KeyTextInput( "输入" );
            Assert.Equal( "中文输入", document.Config.RenderProfiles.Profiles[0].Name );
            client.SetPreeditText( "取消", 1 );
            client.SetPreeditText( "", 0 );
            window.UpdateLayout( );
            Assert.Equal( "中文输入", DisplayedText( presenter ) );
            Assert.Equal( "中文输入", document.Config.RenderProfiles.Profiles[0].Name );
            await Task.CompletedTask;
        }, section: "renderProfiles" );
    }

    private static string DisplayedText( TextPresenter presenter ) => string.Concat( presenter.TextLayout.TextLines
        .SelectMany( line => line.TextRuns )
        .OfType<ShapedTextRun>( )
        .Select( run => run.Text.ToString( ) ) );
}
