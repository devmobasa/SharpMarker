using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    [AvaloniaFact]
    public async Task BadgeControlsSaveTypedVisibilityAndCorner( )
    {
        await With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showFloatingBadge" ) )
                .IsChecked = false;

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgeAlways" ) )
                .IsChecked = true;

            AboutWindowTests.Click( AboutWindowTests.Find<RadioButton>( window,
                FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgePosition" ) + PositionPicker.PlaceInfix + "BottomRight" ) );

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.False( saved.Config.Overlay.ShowFloatingBadge );
            Assert.True( saved.Config.Overlay.FloatingBadgeAlways );
            Assert.Equal( BadgePosition.BottomRight, saved.Config.Overlay.FloatingBadgePosition );
        } );
    }

    [AvaloniaFact]
    public async Task TheShapeSizeToggleIsOnByDefaultAndSavesWhenTurnedOff( )
    {
        await With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var toggle = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "showShapeSize" ) );

            Assert.True( toggle.IsChecked );
            toggle.IsChecked = false;

            Assert.False( document.Config.Drawing.ShowShapeSize );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.False( saved.Config.Drawing.ShowShapeSize );
        } );
    }

    [AvaloniaFact]
    public async Task PdfControlsEditTypedOptionsAndSaveThem( )
    {
        await With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, "pdf" );
            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "pageSize" ) )
                .SelectedItem = "A4";

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "orientation" ) )
                .SelectedItem = "Portrait";

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "fit" ) )
                .SelectedItem = "FitContentToPage";

            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingNames.Pdf, "pageMargin" ) )
                .Value = 36;

            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingNames.Pdf, "contentSourcePadding" ) )
                .Value = 12;

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingNames.Pdf, "labels" ) )
                .IsChecked = true;

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "labelPosition" ) )
                .SelectedItem = "TopRight";

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "labelContent" ) )
                .SelectedItem = "DocumentPage";

            Assert.True( document.Dirty );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.Equal( document.Config.Pdf, saved.Config.Pdf );
            Assert.Equal( (PdfPageSize.A4, PdfOrientation.Portrait, PdfFit.FitContentToPage),
                (saved.Config.Pdf.PageSize, saved.Config.Pdf.Orientation, saved.Config.Pdf.Fit) );

            Assert.Equal( (36, 12, true, PdfLabelPosition.TopRight, PdfLabelContent.DocumentPage),
                (saved.Config.Pdf.PageMargin, saved.Config.Pdf.ContentSourcePadding, saved.Config.Pdf.Labels, saved.Config.Pdf.LabelPosition,
                    saved.Config.Pdf.LabelContent) );
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task FontCycleEditsKeepCommasAndReportUnknownFamiliesAsTypedIssues( )
    {
        await With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var list = AboutWindowTests.Find<ListEditor>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix );
            FontPopoverTests.ChooseTyped( window, "drawing_fontCycle", "Missing, portable face" );
            AboutWindowTests.Click(
                AboutWindowTests.Find<Button>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.AddSuffix ) );

            Assert.Equal( ["Sans", "Monospace", "Serif", "Missing, portable face"], document.Config.Drawing.FontCycle );
            Assert.Contains( new SettingsIssue( "drawing.fontCycle.3", SettingsError.UnknownFont ), document.FontIssues );
            Assert.True( await document.SaveAsync( ) );
            Assert.Contains( new SettingsIssue( "drawing.fontCycle.3", SettingsError.UnknownFont ), document.FontIssues );
            while ( !list.IsEmpty )
            {
                AboutWindowTests.Click( list.Find( ListEditor.RemoveInfix, 0 )! );
            }

            Assert.Empty( document.Config.Drawing.FontCycle );
            Assert.Empty( document.FontIssues );
        } );
    }

    [AvaloniaFact]
    public async Task TheSidebarSelectsSectionsByArrowKeysAndClicksAndTabEntersThePage( )
    {
        await With( async ( window, _, _ ) =>
        {
            var sections = EditorTests.Sections( window );
            Assert.Equal( Captions, sections
                .Items.OfType<ListBoxItem>( )
                .Where( item => item.Tag is string )
                .Select( item => item.Content ) );

            Assert.Equal( ["Overlay", "Drawing", "Output", "Shortcuts", "System"], Headings( sections ) );

            Assert.Equal( "Interface", PageTitle( window ) );

            Assert.True( Item( sections, "ui" )
                .Focus( NavigationMethod.Tab ) );

            // The Drawing heading sits between Colour profiles and Drawing; the arrow keys step over it.
            foreach ( var _ in Enumerable.Range( 0, 7 ) )
            {
                window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );
            }

            window.UpdateLayout( );
            Assert.Same( Item( sections, "drawing" ), sections.SelectedItem );
            Assert.Equal( "Drawing", PageTitle( window ) );
            Assert.Same( Item( sections, "drawing" ), window.FocusManager!.GetFocusedElement( ) );
            Assert.Equal( CompanionTheme.Brushes.Focus, Ring( Item( sections, "drawing" ) )
                .BorderBrush );

            Assert.Null( Ring( Item( sections, "overlay" ) )
                .BorderBrush );

            Assert.Single( window
                .GetVisualDescendants( )
                .OfType<NumericUpDown>( ), field => field.Name == FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );

            Assert.DoesNotContain( window
                .GetVisualDescendants( )
                .OfType<Control>( ), control => control.Name == FieldNames.Of( ConfiguratorSections.Overlay, "defaultMode" ) );

            window.KeyPress( Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null );
            window.UpdateLayout( );
            Assert.Equal( "Colour profiles", PageTitle( window ) );
            window.KeyPress( Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null );
            window.KeyPress( Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null );
            window.KeyPress( Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null );
            window.UpdateLayout( );
            Assert.Equal( "Click highlight", PageTitle( window ) );
            window.KeyPress( Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null );
            window.UpdateLayout( );
            Assert.Equal( "Toolbar", PageTitle( window ) );

            // The page's chosen tab is its first stop, and the next is the tab's first setting.
            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Equal( GeneratedSettingsPage.TabName( ToolbarLayoutSettings.Section, SettingsTabNames.Appearance ), Focused( window ) );
            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Equal( FieldNames.Of( ToolbarLayoutSettings.Section, "enabled" ), Focused( window ) );

            var session = Item( sections, "session" );
            sections.ScrollIntoView( session );
            window.UpdateLayout( );
            var centre = session.TranslatePoint( new Point( session.Bounds.Width / 2, session.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( centre, MouseButton.Left );
            window.MouseUp( centre, MouseButton.Left );
            window.UpdateLayout( );
            Assert.Same( session, sections.SelectedItem );
            Assert.Equal( "Session", PageTitle( window ) );
            await Task.CompletedTask;
        } );
    }

    private static IEnumerable<string> SettingSections( Window window ) => EditorTests.Sections( window )
        .Items.OfType<ListBoxItem>( )
        .Select( item => item.Tag )
        .OfType<string>( )
        .Where( section => section != ConfiguratorSections.Keybindings && SettingsJson.Sections.Contains( section ) );

    /// <summary>
    /// The control that ends each shown row of these settings, unfolded, with where its right edge stands and its width. A setting of
    /// several parts is judged by its whole control: the one that is the row's end. Preview cards span the page below the row.
    /// </summary>
    private static IEnumerable<(Control Control, double Edge, double Width)> RowEnds( Window window, HashSet<string> keys )
    {
        foreach ( var folded in window.GetVisualDescendants( ).OfType<Expander>( ) )
        {
            folded.IsExpanded = true;
        }

        window.UpdateLayout( );

        return window
            .GetVisualDescendants( )
            .OfType<Control>( )
            .Where( control => control is not VisualChoices && control is { Name: { } name, IsEffectivelyVisible: true } && keys.Contains( name ) )
            .Select( control => control
                .GetSelfAndVisualAncestors( )
                .OfType<Control>( )
                .First( part => part.GetVisualParent( ) is AdaptiveRow ) )
            .Select( control => (control, control.TranslatePoint( new Point( control.Bounds.Width, 0 ), window )!.Value.X, control.Bounds.Width) )
            .ToArray( );
    }

    [AvaloniaFact]
    public async Task EveryControlEndsAtOneColumnEdgeAndInputsShareItsWidth( )
    {
        await With( async ( window, _, _ ) =>
        {
            foreach ( var section in SettingSections( window ) )
            {
                EditorTests.SelectSection( window, section );
                var keys = SettingsDefaults
                    .Serialize( new AppConfig( ) )[section]!
                    .AsObject( )
                    .Select( pair => section + "_" + pair.Key )
                    .ToHashSet( );

                // A page in tabs is measured a tab at a time, as only the chosen tab is laid out.
                var shown = new List<(Control Control, double Edge, double Width)>( );
                EditorTests.ForEachTab( window, section, _ => shown.AddRange( RowEnds( window, keys ) ) );

                Assert.NotEmpty( shown );
                Assert.All( shown, end => Assert.Equal( shown[0].Edge, end.Edge, 0.5 ) );
                Assert.All( shown.Where( end => end.Control is not CheckBox ),
                    end => Assert.Equal( end.Control is SegmentedChoice ? SegmentedChoice.ControlWidth : SettingsTheme.ControlWidth, end.Width, 0.5 ) );
            }

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SearchKeepsOnlyRowsWhoseLabelCategoryOrChordMatches( )
    {
        await With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            var search = AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search );
            var bindable = CommandSpecifications
                .All.Where( command => command.Bindable )
                .ToArray( );

            Assert.Equal( bindable.Length, VisibleRows( window )
                .Length );

            // Command IDs stay out of the page's text and appear in each row's tooltip.
            Assert.DoesNotContain( window
                .GetVisualDescendants( )
                .OfType<TextBlock>( ), text => text.Text?.Contains( "tool.shape-pen", StringComparison.Ordinal ) == true );

            Assert.Equal( "Command ID: tool.shape-pen",
                ToolTip.GetTip( AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolShapePen ) ) ) );

            Type( search, "command palette" );
            var paletteRows = bindable.Where( command => command.Label.Contains( "command palette", StringComparison.OrdinalIgnoreCase ) );
            Assert.Equal( Rows( paletteRows ), VisibleRows( window ).Order( ) );

            Assert.Single( VisibleRows( window ) );

            Type( search, "Present" );
            Assert.Equal( Rows( bindable.Where( command => command.Category == "Present" ) ), VisibleRows( window )
                .Order( ) );

            Assert.False( AboutWindowTests.Find<TextBlock>( window, KeybindingNames.SearchEmpty )
                .IsVisible );

            Type( search, "ctrl+alt+v" );
            Assert.Equal( [KeybindingNames.Of( KeybindingNames.Row, CommandIds.EditPaste )], VisibleRows( window ) );

            Type( search, "no binding has this" );
            Assert.Empty( VisibleRows( window ) );
            Assert.True( AboutWindowTests.Find<TextBlock>( window, KeybindingNames.SearchEmpty )
                .IsVisible );

            Type( search, "" );
            Assert.Equal( bindable.Length, VisibleRows( window )
                .Length );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheSaveBarAppearsWithAnEditAndLeavesAfterSaveOrDiscard( )
    {
        await With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            AssertSaved( window );

            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) )
                .Value = 12;

            AssertUnsaved( window );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await Until( ( ) => !AboutWindowTests.Find<Button>( window, EditorNames.Save )
                .IsVisible );

            AssertSaved( window );
            Assert.False( document.Dirty );
            Assert.Equal( 12, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );

            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) )
                .Value = 20;
            SettingsWindowTests.EndFrame( );

            AssertUnsaved( window );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Discard ) );
            await Until( ( ) => !AboutWindowTests.Find<Button>( window, EditorNames.Discard )
                .IsVisible );

            AssertSaved( window );
            Assert.False( document.Dirty );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );
            Assert.Equal( 12m, AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) )
                .Value );

            Assert.Equal( "Drawing", PageTitle( window ) );
        } );
    }
}
