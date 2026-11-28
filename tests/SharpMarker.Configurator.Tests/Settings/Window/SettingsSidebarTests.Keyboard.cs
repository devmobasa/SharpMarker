using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsSidebarTests
{
    [AvaloniaFact]
    public async Task TabFromSearchReachesAVisibleSectionAfterChangedHidesThePreviouslyFocusedSection( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var drawing = Item( window, SettingsCatalogNames.Drawing );
            Assert.True( drawing.Focus( NavigationMethod.Tab ) );
            Assert.Same( drawing, window.FocusManager!.GetFocusedElement( ) );

            ClickHeading( window, SettingsGroupIds.Drawing );
            AssertClosed( window, SettingsGroupIds.Drawing );
            Assert.True( drawing.IsEffectivelyVisible );

            var changed = AboutWindowTests.Find<Button>( window, LocalNames.ChangedView );
            var point = changed.TranslatePoint( new Point( changed.Bounds.Width / 2, changed.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            window.UpdateLayout( );

            Assert.Equal( "Changed", SettingsSearchWindowTests.PageTitle( window ) );
            Assert.Null( EditorTests.Sections( window ).SelectedItem );
            Assert.False( drawing.IsEffectivelyVisible );

            var search = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            Assert.True( search.Focus( ) );
            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Same( changed, window.FocusManager!.GetFocusedElement( ) );

            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            var focused = Assert.IsType<ListBoxItem>( window.FocusManager!.GetFocusedElement( ) );
            Assert.Contains( focused, Sections( window ) );
            Assert.IsType<string>( focused.Tag );
            Assert.True( focused.IsEffectivelyVisible );
            AssertClosed( window, SettingsGroupIds.Drawing );
            Assert.Null( EditorTests.Sections( window ).SelectedItem );
            Assert.Equal( "Changed", SettingsSearchWindowTests.PageTitle( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( RawInputModifiers.Shift )]
    [InlineData( RawInputModifiers.Control )]
    public async Task ModifiedDownFromColourProfilesOpensDrawingAndReachesItsFirstSection( RawInputModifiers modifiers )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, RenderProfileNames.Section );
            var profiles = Item( window, RenderProfileNames.Section );
            Assert.True( profiles.Focus( NavigationMethod.Tab ) );

            ClickHeading( window, SettingsGroupIds.Drawing );
            AssertClosed( window, SettingsGroupIds.Drawing );
            Assert.False( Item( window, SettingsCatalogNames.Drawing ).IsEffectivelyVisible );
            Assert.Same( profiles, window.FocusManager!.GetFocusedElement( ) );
            Assert.Same( profiles, EditorTests.Sections( window ).SelectedItem );

            window.KeyPress( Key.Down, modifiers, PhysicalKey.ArrowDown, null );
            window.UpdateLayout( );

            var drawing = Item( window, SettingsCatalogNames.Drawing );
            Assert.Same( drawing, window.FocusManager!.GetFocusedElement( ) );
            AssertOpen( window, SettingsGroupIds.Drawing );
            if ( modifiers == RawInputModifiers.Shift )
            {
                Assert.Same( drawing, EditorTests.Sections( window ).SelectedItem );
                Assert.Equal( "Drawing", SettingsSearchWindowTests.PageTitle( window ) );
            }
            else
            {
                Assert.Same( profiles, EditorTests.Sections( window ).SelectedItem );
                Assert.Equal( "Colour profiles", SettingsSearchWindowTests.PageTitle( window ) );
            }

            await Task.CompletedTask;
        } );
    }
}

file static class LocalNames
{
    internal const string ChangedView = "changed_settings";
}
