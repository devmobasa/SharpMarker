using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Tessera;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator.Tests;

/// <summary>The sidebar's captions, icons and collapsible groups through the window's navigation and real pointer input.</summary>
public sealed partial class SettingsSidebarTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task GeneralIsOnlyASidebarCaptionAndItsAccessibleNameKeepsTheGroupAndCount( bool chinese )
    {
        var text = Text( chinese );
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            window.Rebuild( );
            foreach ( var section in new[] { "overlay", "drawing" } )
            {
                EditorTests.SelectSection( window, section );
                var item = Item( window, section );
                Assert.Equal( chinese ? "常规" : "General", item.Content );
                var title = SettingsCatalog.Title( section, text );
                var name = chinese ? title + "：常规" : title + ": General";
                Assert.Equal( text.Editor.ChangedSection( name, section == "drawing" ? 1 : 0 ), AutomationProperties.GetName( item ) );
                Assert.Equal( title, SettingsSearchWindowTests.PageTitle( window ) );
            }

            foreach ( var item in Sections( window ).Where( item => item.Tag is string and not ("overlay" or "drawing") ) )
            {
                Assert.Equal( SettingsCatalog.Title( ( string ) item.Tag!, text ), item.Content );
            }

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EverySectionAndChangedDrawDistinctIconsInTheirTextColourAndSelectionBrightensThem( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var geometries = new HashSet<Geometry>( );
            foreach ( var item in Sections( window ).Where( item => item.Tag is string ) )
            {
                var geometry = NavigationIcon.GetGeometry( item );
                Assert.NotNull( geometry );
                Assert.True( geometries.Add( geometry ), item.Name );
                var icon = Icon( item );
                Assert.Same( geometry, icon.Data );
                Assert.Equal( (16, 16, 1.5), (icon.Width, icon.Height, icon.StrokeThickness) );
                Assert.Equal( (PenLineCap.Round, PenLineJoin.Round), (icon.StrokeLineCap, icon.StrokeJoin) );
                Assert.Equal( item.Foreground, icon.Stroke );
            }

            var drawing = Item( window, "drawing" );
            var muted = Icon( drawing ).Stroke;
            EditorTests.SelectSection( window, "drawing" );
            Assert.NotEqual( muted, Icon( drawing ).Stroke );
            Assert.Equal( drawing.Foreground, Icon( drawing ).Stroke );
            EditorTests.SelectSection( window, "ui" );
            Assert.Equal( muted, Icon( drawing ).Stroke );

            var changed = AboutWindowTests.Find<Button>( window, "changed_settings" );
            var changedIcon = Icon( changed );
            Assert.NotNull( changedIcon.Data );
            Assert.Equal( (16, 16, 1.5), (changedIcon.Width, changedIcon.Height, changedIcon.StrokeThickness) );
            Assert.Equal( changed.Foreground, changedIcon.Stroke );
            changed.Foreground = Brushes.Red;
            Assert.Equal( Brushes.Red, changedIcon.Stroke );
            var firstIcon = Icon( Item( window, "ui" ) );
            Assert.Equal( firstIcon.TranslatePoint( default, window )!.Value.X, changedIcon.TranslatePoint( default, window )!.Value.X, 0.5 );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task HeadingClicksToggleOnlyTheirGroupAndKeepTheSelectedSectionAndPage( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "drawing" );
            var selected = EditorTests.Sections( window ).SelectedItem;
            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content;
            ClickHeading( window, "drawing" );
            AssertClosed( window, "drawing" );
            Assert.True( Item( window, "overlay" ).IsVisible );
            Assert.True( Item( window, "capture" ).IsVisible );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            ClickHeading( window, "drawing" );
            AssertOpen( window, "drawing" );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task HeadingTouchTapsToggleOnlyTheirGroupAndKeepTheSelectedSectionAndPageAfterRelease( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "drawing" );
            var selected = EditorTests.Sections( window ).SelectedItem;
            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content;
            AssertOpen( window, "drawing" );

            var point = HeadingPoint( window, "drawing" );
            using var firstTouch = window.TouchBegin( point );
            window.UpdateLayout( );

            AssertClosed( window, "drawing" );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );

            window.TouchEnd( firstTouch, point );
            await AboutWindowTests.Settle( );
            window.UpdateLayout( );

            AssertClosed( window, "drawing" );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );

            point = HeadingPoint( window, "drawing" );
            using var secondTouch = window.TouchBegin( point );
            window.TouchEnd( secondTouch, point );
            await AboutWindowTests.Settle( );
            window.UpdateLayout( );

            AssertOpen( window, "drawing" );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
        } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HeadingRightClicksKeepTheGroupStateSelectedSectionAndPage( bool collapsed )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "drawing" );
            var selected = EditorTests.Sections( window ).SelectedItem;
            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content;
            if ( collapsed )
            {
                ClickHeading( window, "drawing" );
                AssertClosed( window, "drawing" );
            }
            else
            {
                AssertOpen( window, "drawing" );
            }

            var point = HeadingPoint( window, "drawing" );
            window.MouseDown( point, MouseButton.Right );

            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            Assert.Equal( collapsed, Heading( window, "drawing" ).Classes.Contains( NavigationGroups.CollapsedClass ) );

            window.MouseUp( point, MouseButton.Right );
            await AboutWindowTests.Settle( );
            window.UpdateLayout( );

            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            if ( collapsed )
            {
                AssertClosed( window, "drawing" );
            }
            else
            {
                AssertOpen( window, "drawing" );
            }
        } );
    }

    [AvaloniaFact]
    public async Task ASelectedSectionInACollapsedGroupRemainsInTabNavigationWithoutChangingThePage( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "drawing" );
            var selected = Item( window, "drawing" );
            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content;
            ClickHeading( window, "drawing" );
            var search = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            var changed = AboutWindowTests.Find<Button>( window, "changed_settings" );
            Assert.True( search.Focus( ) );

            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Same( changed, window.FocusManager!.GetFocusedElement( ) );
            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Same( selected, window.FocusManager!.GetFocusedElement( ) );

            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            var pageFocus = Assert.IsAssignableFrom<Control>( window.FocusManager!.GetFocusedElement( ) );
            Assert.Contains( AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ), pageFocus.GetVisualAncestors( ) );
            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( selected, window.FocusManager!.GetFocusedElement( ) );

            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( changed, window.FocusManager!.GetFocusedElement( ) );
            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( search, window.FocusManager!.GetFocusedElement( ) );

            Assert.Contains( NavigationGroups.CollapsedClass, Heading( window, "drawing" ).Classes );
            Assert.Same( selected, EditorTests.Sections( window ).SelectedItem );
            Assert.Same( page, AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            Assert.Equal( "Drawing", SettingsSearchWindowTests.PageTitle( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ClosedGroupsSurviveRebuildAndRetextForTheWindowsLifetime( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "drawing" );
            ClickHeading( window, "drawing" );
            AssertClosed( window, "drawing" );
            window.Rebuild( );
            AssertClosed( window, "drawing" );
            Assert.True( window.ApplyLanguage( Text( true ) ) );
            window.UpdateLayout( );
            AssertClosed( window, "drawing" );
            Assert.True( window.ApplyLanguage( Text( false ) ) );
            window.UpdateLayout( );
            AssertClosed( window, "drawing" );
            ClickHeading( window, "drawing" );
            AssertOpen( window, "drawing" );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ChangingLanguageKeepsEveryHeadingVisibleAndOnlyDrawingsSectionsHidden( bool chinese )
    {
        await SettingsWindowTests.WithText( Text( chinese ), async ( window, _, _ ) =>
        {
            ClickHeading( window, "drawing" );
            AssertClosed( window, "drawing" );

            Assert.True( window.ApplyLanguage( Text( !chinese ) ) );
            window.UpdateLayout( );

            foreach ( var group in new[] { "overlay", "drawing", "output", "shortcuts", "system" } )
            {
                Assert.True( Heading( window, group ).IsVisible, group );
                if ( group == "drawing" )
                {
                    AssertClosed( window, group );
                }
                else
                {
                    AssertOpen( window, group );
                }
            }

            Assert.True( Item( window, "ui" ).IsVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "search" )]
    [InlineData( "changed" )]
    [InlineData( "showSection" )]
    [InlineData( "showSelectedSection" )]
    [InlineData( "selection" )]
    [InlineData( "keyboard" )]
    public async Task ChoosingASectionRevealsItsClosedGroup( string route )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, route == "showSelectedSection" ? "drawing" : "renderProfiles" );
            ClickHeading( window, "drawing" );
            AssertClosed( window, "drawing" );
            switch ( route )
            {
                case "search":
                    SettingsSearchWindowTests.Search( window, "thickness" );
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                        SearchResultsView.ResultName( SearchKind.Setting, "drawing", "defaultThickness" ) ) );

                    break;
                case "changed":
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_drawing_defaultThickness" ) );

                    break;
                case "showSection":
                case "showSelectedSection":
                    typeof( EditorWindow ).GetMethod( "ShowSection", BindingFlags.Instance | BindingFlags.NonPublic )!.Invoke( window, ["drawing"] );

                    break;
                case "selection":
                    EditorTests.SelectSection( window, "drawing" );

                    break;
                case "keyboard":
                    Item( window, "renderProfiles" ).Focus( );
                    window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );

                    break;
            }

            window.UpdateLayout( );
            AssertOpen( window, "drawing" );
            Assert.Same( Item( window, "drawing" ), EditorTests.Sections( window ).SelectedItem );
            Assert.Equal( "Drawing", SettingsSearchWindowTests.PageTitle( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ClosedHeadingsSummarizeChangesAndDescribeTheirOpenStateInTheSelectedLanguage( bool chinese )
    {
        await SettingsWindowTests.WithText( Text( chinese ), async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, "overlay", "showFloatingBadge" );
            var heading = Heading( window, "overlay" );
            Assert.Equal( chinese ? "叠层：已展开" : "Overlay: expanded", AutomationProperties.GetHelpText( heading ) );
            ClickHeading( window, "overlay" );
            AssertClosed( window, "overlay" );
            Assert.Equal( chinese ? "叠层：已收起" : "Overlay: collapsed", AutomationProperties.GetHelpText( heading ) );
            var badge = heading.GetVisualDescendants( ).OfType<CountBadge>( ).Single( );
            Assert.False( badge.IsVisible );
            document.Update( config => config with
            {
                Toolbar = config.Toolbar with { IdleFade = false },
                Drawing = config.Drawing with { DefaultThickness = 18 }
            } );

            window.Rebuild( );
            Assert.Equal( "1", badge.Text );
            AboutWindowTests.Find<CheckBox>( window, "overlay_showFloatingBadge" ).IsChecked = false;
            SettingsWindowTests.EndFrame( );
            Assert.Equal( CountKind.Changed, badge.Kind );
            Assert.Equal( "2", badge.Text );
            ClickHeading( window, "overlay" );
            AssertOpen( window, "overlay" );
            Assert.False( badge.IsVisible );
            Assert.Equal( chinese ? "叠层：已展开" : "Overlay: expanded", AutomationProperties.GetHelpText( heading ) );
            ClickHeading( window, "overlay" );
            Assert.Equal( "2", badge.Text );
            await Task.CompletedTask;
        } );
    }

    private static ConfiguratorText Text( bool chinese )
    {
        if ( chinese )
        {
            return ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        }

        return ConfiguratorText.English;
    }

    private static ListBoxItem[] Sections( Window window ) => EditorTests
        .Sections( window ).Items
        .OfType<ListBoxItem>( )
        .ToArray( );

    private static ListBoxItem Item( Window window, string section ) => Sections( window )
        .Single( item => Equals( item.Tag, section ) );

    private static ListBoxItem Heading( Window window, string group ) => Sections( window )
        .Single( item => item.Name == "group_" + group );

    private static Path Icon( Control control ) => control
        .GetVisualDescendants( )
        .OfType<Path>( )
        .Single( path => path.Data is not null );

    private static void ClickHeading( Window window, string group )
    {
        var point = HeadingPoint( window, group );
        window.MouseDown( point, MouseButton.Left );
        window.MouseUp( point, MouseButton.Left );
        window.UpdateLayout( );
    }

    private static Point HeadingPoint( Window window, string group )
    {
        var heading = Heading( window, group );

        return heading.TranslatePoint( new Point( heading.Bounds.Width / 2, heading.Bounds.Height / 2 ), window )!.Value;
    }

    private static void AssertClosed( Window window, string group )
    {
        Assert.Contains( NavigationGroups.CollapsedClass, Heading( window, group ).Classes );
        foreach ( var section in SettingsSections.Groups.Single( entry => entry.Id == group ).Sections )
        {
            var item = Item( window, section );
            Assert.Equal( item.IsSelected, item.IsVisible );
        }
    }

    private static void AssertOpen( Window window, string group )
    {
        Assert.DoesNotContain( NavigationGroups.CollapsedClass, Heading( window, group ).Classes );
        foreach ( var section in SettingsSections.Groups.Single( entry => entry.Id == group ).Sections )
        {
            Assert.True( Item( window, section ).IsVisible );
        }
    }
}
