using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class FieldTargetCoverageTests
{
    [Theory]
    [InlineData( "toolbar.layoutOverrides" )]
    [InlineData( "boards.templates" )]
    [InlineData( "keybindings.count" )]
    public void FieldsWithoutSettingsRowsAreRejected( string value )
    {
        Assert.Null( ConfiguratorFieldTarget.Parse( value ) );
    }

    [AvaloniaFact]
    public async Task AnUnavailableTargetFallsBackToTheSearchBox( )
    {
        var target = Assert.IsType<ConfiguratorFieldTarget>( ConfiguratorFieldTarget.Parse( "ui.language" ) );
        await SettingsWindowTests.With( async ( _, document, _ ) =>
        {
            var window = new EditorWindow( document, ConfiguratorText.English, section: target.Section, field: target ) { IsEnabled = false };
            window.Show( );
            try
            {
                var field = AboutWindowTests.Find<Control>( window, "ui_language" );
                var row = field
                    .GetLogicalAncestors( )
                    .OfType<Border>( )
                    .First( border => border.Parent is StackPanel );

                (( StackPanel ) row.Parent!).Children.Remove( row );
                window.IsEnabled = true;
                await AboutWindowTests.Settle( );
                Assert.Same( AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch ), window.FocusManager!.GetFocusedElement( ) );
            }
            finally
            {
                window.Close( );
            }
        } );
    }

    public static IEnumerable<object[]> FieldTargets => ConfigJson.Default.AppConfig.Properties
        .Where( section => section.Get is not null )
            .SelectMany( section => ConfigJson.Default.GetTypeInfo( section.PropertyType )!.Properties
                .Select( property => section.Name + "." + property.Name ) )
            .Select( ConfiguratorFieldTarget.Parse )
            .OfType<ConfiguratorFieldTarget>( )
            .Select( target => new object[] { target.ToString( ) } );

    [AvaloniaTheory]
    [MemberData( nameof( FieldTargets ) )]
    public async Task EveryAcceptedTargetReceivesFocusInsideThePageViewport( string value )
    {
        var target = Assert.IsType<ConfiguratorFieldTarget>( ConfiguratorFieldTarget.Parse( value ) );
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );
            var focused = window.FocusManager!.GetFocusedElement( ) as Control;
            Assert.True( focused is not null, value );
            var editor = AboutWindowTests.Find<Control>( window, EditorName( target ) );
            if ( focused is Border row && RowSpotlight.IsShown( row ) )
            {
                Assert.Contains( editor, row.GetVisualDescendants( ) );
            }
            else
            {
                Assert.Contains( editor, focused.GetSelfAndVisualAncestors( ) );
            }

            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
            Assert.True( focused.GetVisualAncestors( ).Contains( page ), value );
            var point = focused.TranslatePoint( default, page )!.Value;
            Assert.True( new Rect( page.Bounds.Size ).Contains( new Rect( point, focused.Bounds.Size ) ), value );
        }, section: target.Section, field: target, minimum: true );
    }

    private static string EditorName( ConfiguratorFieldTarget target )
    {
        if ( target is { Section: "ui", Key: "theme" } )
        {
            return "ui_theme_card_Auto";
        }

        if ( target.Section == ToolbarLayoutSettings.Section && ToolbarLayoutSettings.Rows.Any( row => row.Key == target.Key ) )
        {
            return ToolbarNames.LayoutRow( target.Key );
        }

        if ( target is { Section: RenderProfileNames.Section, Key: RenderProfileNames.ProfilesKey } )
        {
            return RenderProfileFields.Add;
        }

        if ( target is { Section: RenderProfileNames.Section, Key: RenderProfileNames.ActiveKey } )
        {
            return "profile_pick_normal";
        }

        if ( target is { Section: DragSettingNames.Drawing, Key: DragSettingNames.DragTools } )
        {
            return string.Join( '.', FieldNames.Of( target.Section, target.Key ), DragSettingNames.Left, DragSettingNames.DragTool );
        }

        return FieldNames.Of( target.Section, target.Key );
    }
}
