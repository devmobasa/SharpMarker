using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The font picker and the list editor, alone and as the Drawing page uses them.</summary>
public sealed class FontAndListControlsTests
{
    private const string ListName = "list";

    private static readonly FontCatalog Fonts = new( [new FontFamily( "Zeta Mono", true ), new FontFamily( "Alpha Sans" )] );

    [AvaloniaFact]
    public void TheFontButtonListsInstalledFamiliesEachInItsOwnFace( )
    {
        var typed = new List<string>( );
        var field = new FontField( ConfiguratorText.English.Controls, "font", "Font family", typed.Add, ConfiguratorText.English.Structure );
        field.Populate( Fonts );

        Assert.Equal( ["Alpha Sans", "Monospace", "Sans", "Serif", "Zeta Mono"], field.Families );
        Assert.Equal( "Zeta Mono", FontField.Face( "Zeta Mono" ).FontFamily.Name );

        Assert.Empty( typed );
    }

    [AvaloniaFact]
    public void WhileTheCatalogIsLoadingTheButtonKeepsItsAuthoredFamily( )
    {
        var typed = new List<string>( );
        var field = new FontField( ConfiguratorText.English.Controls, "font", "Font family", typed.Add, ConfiguratorText.English.Structure );
        field.Show( "Sans" );

        Assert.Contains( "Sans", field.Families );
        Assert.Empty( typed );
        Assert.Equal( "Sans", field.Value );

        Assert.Empty( typed );
    }

    [AvaloniaFact]
    public void AnIssueShowsUnderTheBoxAndClears( )
    {
        var field = new FontField( ConfiguratorText.English.Controls, "font", "Font family", _ => { }, ConfiguratorText.English.Structure );

        field.ShowIssue( SettingsError.UnknownFont );
        Assert.Equal( ConfiguratorText.English.Controls.FontUnavailable, field.IssueText );

        field.ShowIssue( SettingsError.FontCatalogUnavailable );
        Assert.Equal( ConfiguratorText.English.Controls.FontCatalogUnavailable, field.IssueText );

        field.ShowIssue( null );
        Assert.Null( field.IssueText );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task TheFamilyBoxEditsResetsAndFlagsAMissingFamilyOnItsRow( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var combo = FontPopoverTests.Field( window, "drawing_fontFamily" );
            var issue = AboutWindowTests.Find<TextBlock>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontFamily" ) + FontField.IssueSuffix );
            Assert.Equal( "Sans", combo.Value );
            Assert.NotEmpty( combo.Families );
            Assert.False( issue.IsVisible );

            FontPopoverTests.ChooseTyped( combo, "Definitely Missing Face" );

            Assert.Equal( "Definitely Missing Face", document.Config.Drawing.FontFamily );
            Assert.True( issue.IsVisible );
            Assert.Equal( ConfiguratorText.English.Controls.FontUnavailable, issue.Text );
            Assert.True(
                AboutWindowTests.Find<Control>( window, FieldNames.Modified( FieldNames.Of( SettingsCatalogNames.Drawing, "fontFamily" ) ) ).IsVisible );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "fontFamily" ) ) ) );
            SettingsWindowTests.EndFrame( );

            Assert.Equal( "Sans", document.Config.Drawing.FontFamily );
            Assert.Equal( "Sans", combo.Value );
            Assert.False( issue.IsVisible );
            Assert.Equal( "Font family, Sans", AutomationProperties.GetName( combo.Button ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public void TheFamilyButtonsNameSaysTheFamily( )
    {
        var field = new FontField( ConfiguratorText.English.Controls, "font", "Font family", _ => { }, ConfiguratorText.English.Structure );

        field.Show( "Alpha Sans" );
        Assert.Equal( "Font family, Alpha Sans", AutomationProperties.GetName( field.Button ) );

        field.Show( null );
        Assert.Equal( "Font family, None", AutomationProperties.GetName( field.Button ) );
    }

    [AvaloniaFact]
    public async Task TheFontCycleListAddsMovesRemovesAndSaysWhenItIsEmpty( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var list = AboutWindowTests.Find<ListEditor>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix );
            var empty = AboutWindowTests.Find<TextBlock>( window,
                FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix + ListEditor.EmptySuffix );

            Assert.Equal( ["Sans", "Monospace", "Serif"], list.Items );
            Assert.False( empty.IsVisible );

            AboutWindowTests.Click( list.Find( ListEditor.DownInfix, 0 )! );
            Assert.Equal( ["Monospace", "Sans", "Serif"], document.Config.Drawing.FontCycle );

            AboutWindowTests.Click( list.Find( ListEditor.UpInfix, 2 )! );
            Assert.Equal( ["Monospace", "Serif", "Sans"], document.Config.Drawing.FontCycle );

            AboutWindowTests.Click( list.Find( ListEditor.RemoveInfix, 1 )! );
            Assert.Equal( ["Monospace", "Sans"], document.Config.Drawing.FontCycle );

            var adder = FontPopoverTests.Field( window, "drawing_fontCycle" );
            adder.Populate( Fonts );
            FontPopoverTests.ChooseTyped( adder, "serif" );
            AboutWindowTests.Click(
                AboutWindowTests.Find<Button>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.AddSuffix ) );

            Assert.Equal( ["Monospace", "Sans", "Serif"], document.Config.Drawing.FontCycle );

            while ( !list.IsEmpty )
            {
                AboutWindowTests.Click( list.Find( ListEditor.RemoveInfix, 0 )! );
            }

            Assert.Empty( document.Config.Drawing.FontCycle );
            Assert.True( adder.Button.IsFocused );
            Assert.True( empty.IsVisible );
            Assert.Equal( "Empty disables cycling.", empty.Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AResetOrAReloadRefreshesTheFontCycleList( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var list = AboutWindowTests.Find<ListEditor>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix );
            AboutWindowTests.Click( list.Find( ListEditor.RemoveInfix, 0 )! );
            Assert.Equal( 2, list.Items.Length );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) ) ) );
            Assert.Equal( ["Sans", "Monospace", "Serif"], list.Items );

            document.Update( config => config with { Drawing = config.Drawing with { FontCycle = ["Serif"] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            Assert.Equal( ["Serif"],
                AboutWindowTests.Find<ListEditor>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix ).Items );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AFontThatIsNotInstalledGetsANoteOnItsListRow( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Drawing = config.Drawing with { FontCycle = ["Sans", "Missing Face"] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );

            var notes = AboutWindowTests
                .Find<ListEditor>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontCycle" ) + FieldNames.ListSuffix )
                .GetLogicalDescendants( )
                .OfType<TextBlock>( )
                .Where( text => text.Text == ConfiguratorText.English.Controls.FontUnavailable )
                .ToArray( );

            Assert.Single( notes );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public void TheListEditorKeepsDuplicatesOutAndNamesItsButtons( )
    {
        var changes = new List<ImmutableArray<string>>( );
        var list = new ListEditor( ConfiguratorText.English.Controls, ListName, "Nothing here.", text => text.ToUpperInvariant( ), changes.Add );

        Assert.True( list.Add( " one " ) );
        Assert.False( list.Add( "ONE" ) );
        Assert.False( list.Add( "  " ) );
        Assert.True( list.Add( "two" ) );

        Assert.Equal( ["one", "two"], changes[^1] );
        Assert.Equal( 2, changes.Count );
        Assert.Equal( "Move ONE up", AutomationProperties.GetName( list.Find( ListEditor.UpInfix, 0 )! ) );
        Assert.Equal( "Remove TWO", AutomationProperties.GetName( list.Find( ListEditor.RemoveInfix, 1 )! ) );
        Assert.False( list.Find( ListEditor.UpInfix, 0 )!.IsEnabled );
        Assert.False( list.Find( ListEditor.DownInfix, 1 )!.IsEnabled );
        Assert.True( list.Find( ListEditor.DownInfix, 0 )!.IsEnabled );
    }

    [AvaloniaFact]
    public void TheListEditorWorksFromTheKeyboardAndKeepsTheFocusOnTheMovedItem( )
    {
        var list = new ListEditor( ConfiguratorText.English.Controls, ListName, "Nothing here.", text => text, _ => { } );
        list.Show( ["a", "b", "c"] );
        var window = new Window { Content = list, Width = 400, Height = 300 };
        window.Show( );
        window.UpdateLayout( );
        Assert.True( list.Find( ListEditor.DownInfix, 0 )!.Focus( NavigationMethod.Tab ) );

        window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
        window.UpdateLayout( );

        Assert.Equal( ["b", "a", "c"], list.Items );
        Assert.Equal( ListEditor.PartName( ListName, ListEditor.DownInfix, 1 ), (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );

        window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
        window.UpdateLayout( );

        Assert.Equal( ["b", "c", "a"], list.Items );
        Assert.Equal( ListEditor.PartName( ListName, ListEditor.UpInfix, 2 ), (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
        window.Close( );
    }
}
