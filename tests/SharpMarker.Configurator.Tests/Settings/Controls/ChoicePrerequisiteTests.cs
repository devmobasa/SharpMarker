using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Rows that apply only while a choice holds one value, as PDF export's custom size needs the Custom page size, dim while it holds another
/// and say so once; and a switch left unset where unset means off, as native tablet input, dims what needs it.
/// </summary>
public sealed class ChoicePrerequisiteTests
{
    private const string Pdf = SettingNames.Pdf;

    /// <summary>The border of a row: the ancestor of its control that holds the named note.</summary>
    private static Border Row( Window window, string section, string key, string suffix ) => AboutWindowTests
        .Find<Control>( window, FieldNames.Of( section, key ) )
        .GetVisualAncestors( )
        .OfType<Border>( )
        .First( row => row
            .GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Any( block => block.Name == FieldNames.Of( section, key ) + suffix ) );

    private static TextBlock Note( Window window, string key ) =>
        AboutWindowTests.Find<TextBlock>( window, FieldNames.Of( Pdf, key ) + StructureNames.ChoiceNoteSuffix );

    [AvaloniaFact]
    public async Task TheCustomSizeDimsUntilTheCustomPageSizeIsChosen( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, Pdf );
            var width = Row( window, Pdf, "customWidth", StructureNames.ChoiceNoteSuffix );
            var height = Row( window, Pdf, "customHeight", StructureNames.ChoiceNoteSuffix );

            Assert.Equal( (StructureNames.InactiveOpacity, StructureNames.InactiveOpacity), (width.Opacity, height.Opacity) );
            Assert.Equal( "Used when Page size is Custom", Note( window, "customWidth" ).Text );
            Assert.True( Note( window, "customWidth" ).IsEffectivelyVisible );
            Assert.False( Note( window, "customHeight" ).IsEffectivelyVisible );
            Assert.Equal( 0, width.Margin.Left );

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( Pdf, "pageSize" ) ).SelectedItem = nameof( PdfPageSize.Custom );

            Assert.Equal( PdfPageSize.Custom, document.Config.Pdf.PageSize );
            Assert.Equal( (1.0, 1.0), (width.Opacity, height.Opacity) );

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( Pdf, "pageSize" ) ).SelectedItem = nameof( PdfPageSize.A4 );

            Assert.Equal( (StructureNames.InactiveOpacity, StructureNames.InactiveOpacity), (width.Opacity, height.Opacity) );

            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// Rows are dimmed from the configuration each time the pages are built: a rebuild and a language switch keep the custom size active
    /// while Custom is chosen, and a reset to the defaults dims it again.
    /// </summary>
    [AvaloniaFact]
    public async Task DimmingFollowsARebuildALanguageSwitchAndAReset( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Pdf = config.Pdf with { PageSize = PdfPageSize.Custom } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, Pdf );
            Assert.Equal( 1, Row( window, Pdf, "customWidth", StructureNames.ChoiceNoteSuffix ).Opacity );

            window.ApplyLanguage( ConfiguratorTestText.ForScenario( null ) );
            window.UpdateLayout( );
            Assert.Equal( 1, Row( window, Pdf, "customWidth", StructureNames.ChoiceNoteSuffix ).Opacity );

            document.Update( _ => new AppConfig( ) );
            window.Rebuild( );
            Assert.Equal( StructureNames.InactiveOpacity, Row( window, Pdf, "customWidth", StructureNames.ChoiceNoteSuffix ).Opacity );

            await Task.CompletedTask;
        } );
    }

    /// <summary>The label template needs labels on and the custom template chosen; it stays indented below Show labels.</summary>
    [AvaloniaFact]
    public async Task TheLabelTemplateNeedsLabelsAndTheCustomTemplate( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, Pdf );
            var template = Row( window, Pdf, "labelTemplate", StructureNames.ChoiceNoteSuffix );
            Assert.Equal( StructureNames.InactiveOpacity, template.Opacity );
            Assert.Equal( StructureNames.DependentIndent, template.Margin.Left );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( Pdf, "labels" ) ).IsChecked = true;
            Assert.Equal( 1, template.Opacity );

            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( Pdf, "labelContent" ) ).SelectedItem = nameof( PdfLabelContent.BoardAndPage );
            Assert.Equal( PdfLabelContent.BoardAndPage, document.Config.Pdf.LabelContent );
            Assert.Equal( StructureNames.InactiveOpacity, template.Opacity );

            await Task.CompletedTask;
        } );
    }

    [Fact]
    public void SearchSaysWhichChoiceAResultNeeds( )
    {
        var results = SettingsSearch.Find( new AppConfig( ), "custom width", ConfiguratorText.English );
        var width = results
            .SelectMany( group => group.Results )
            .Single( result => result.Key == "customWidth" );

        Assert.Equal( "Requires Page size: Custom", width.Requires );
    }

    /// <summary>A row needing a switch and a choice names both, as either can leave it doing nothing.</summary>
    [Fact]
    public void SearchSaysBothWhatARowNeeds( )
    {
        var results = SettingsSearch.Find( new AppConfig( ), "label template", ConfiguratorText.English );
        var template = results
            .SelectMany( group => group.Results )
            .Single( result => result.Key == "labelTemplate" );

        Assert.Equal( "Requires Show labels and Label content: Custom template", template.Requires );
    }

    /// <summary>Native tablet input left unset follows its rollout default, off, so pressure and the eraser end dim until it is turned on.</summary>
    [AvaloniaFact]
    public async Task AnUnsetSwitchThatMeansOffDimsWhatNeedsIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Tablet );
            Assert.Null( document.Config.Tablet.Enabled );
            var pressure = Row( window, SettingsCatalogNames.Tablet, "pressure", StructureNames.NoteSuffix );
            Assert.Equal( StructureNames.InactiveOpacity, pressure.Opacity );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Tablet, "enabled" ) ).IsChecked = true;

            Assert.True( document.Config.Tablet.Enabled );
            Assert.Equal( 1, pressure.Opacity );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Tablet, "enabled" ) ).IsChecked = false;

            Assert.False( document.Config.Tablet.Enabled );
            Assert.Equal( StructureNames.InactiveOpacity, pressure.Opacity );

            await Task.CompletedTask;
        } );
    }
}
