using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator.Tests;

/// <summary>Headless Settings renders Chinese metadata and searches both selected and canonical text.</summary>
public sealed class SimplifiedChineseSettingsWindowTests
{
    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task EverySectionShowsChineseMetadataOnEverySettingRow( )
    {
        var text = ChineseSettings( );
        await PresetsTestHost.Run( host =>
        {
            var data = SettingsDefaults.Serialize( host.Document.Config );
            foreach ( var section in SettingsSections.Available( ) )
            {
                EditorTests.SelectSection( host.Window, section );
                var sidebar = Assert.IsType<ListBoxItem>( EditorTests.Sections( host.Window ).SelectedItem );
                var caption = section is "overlay" or "drawing" ? "常规" : SettingsCatalog.Title( section, text );
                Assert.Equal( caption, sidebar.Content );
                Assert.Equal( PageTitle( section, text ), host.Text( EditorNames.PageTitle ) );
                AssertSectionDescription( host, section, text );
                if ( data[section] is not System.Text.Json.Nodes.JsonObject settings )
                {
                    continue;
                }

                foreach ( var child in SettingsSections.EmbeddedIn( section ) )
                {
                    foreach ( var key in data[child]!.AsObject( ).Select( pair => pair.Key ) )
                    {
                        AssertRow( host, child, key, text );
                    }
                }

                var keys = settings
                    .Select( pair => pair.Key )
                    .Where( key => IsMetadataRow( section, key ) );
                foreach ( var key in keys )
                {
                    AssertRow( host, section, key, text );
                }

                if ( section == ToolbarLayoutSettings.Section )
                {
                    AssertLayoutRows( host, text );
                }
            }

            return Task.CompletedTask;
        }, section: "ui", text: text );
    }

    [AvaloniaTheory]
    [InlineData( "始描边", SettingsCatalogNames.Drawing, "defaultThickness", "默认粗细" )]
    [InlineData( "描边宽度", SettingsCatalogNames.Drawing, "defaultThickness", "默认粗细" )]
    [InlineData( "描边 width", SettingsCatalogNames.Drawing, "defaultThickness", "默认粗细" )]
    [InlineData( "stroke width", SettingsCatalogNames.Drawing, "defaultThickness", "默认粗细" )]
    [InlineData( "default thickness", SettingsCatalogNames.Drawing, "defaultThickness", "默认粗细" )]
    [InlineData( "最轻触压", "tablet", "minimumWidth", "最轻触压宽度" )]
    [InlineData( "lightest pressure", "tablet", "minimumWidth", "最轻触压宽度" )]
    [InlineData( "动保存", "session", "autosaveSeconds", "自动保存" )]
    [InlineData( "longest wait", "session", "autosaveSeconds", "自动保存" )]
    [InlineData( "区域设置", "ui", "language", "语言 / Language" )]
    [InlineData( "locale", "ui", "language", "语言 / Language" )]
    [InlineData( "英语", "ui", "language", "语言 / Language" )]
    public async Task ChineseMidPhraseAndEnglishQueriesFindTheSameSetting( string query, string section, string key, string label )
    {
        var text = ChineseSettings( );
        await PresetsTestHost.Run( host =>
        {
            host.Type( EditorNames.SettingsSearch, query );
            host.Window.UpdateLayout( );
            Assert.Equal( "搜索结果", host.Text( EditorNames.PageTitle ) );
            var result = host.Find<Button>( SearchResultsView.ResultName( SearchKind.Setting, section, key ) );
            var blocks = result
                .GetVisualDescendants( )
                .OfType<TextBlock>( );
            Assert.Contains( blocks, block => RenderedText( block ) == label );
            if ( label.Contains( query, StringComparison.Ordinal ) )
            {
                Assert.Contains( blocks, block => block.Inlines?.OfType<Run>( ).Any( run =>
                    run.Text == query && run.FontWeight == CompanionTheme.Type.BodyStrong.Weight ) == true );
            }

            Assert.Equal( text.Search.ResultName( label, SettingsCatalog.Title( section, text ) ), AutomationProperties.GetName( result ) );
            AboutWindowTests.Click( result );
            host.Window.UpdateLayout( );
            Assert.Equal( SettingsCatalog.Title( section, text ), host.Text( EditorNames.PageTitle ) );
            AssertRow( host, section, key, text );

            return Task.CompletedTask;
        }, section: "ui", text: text );
    }

    [Fact]
    public void EmptyQueryHasNoSettingsResultsInTheShippedChineseCatalogue( ) =>
        Assert.Empty( SettingsSearch.Find( new AppConfig( ), " ", ChineseSettings( ) ) );

    [Theory]
    [InlineData( "stroke width", SettingsCatalogNames.Drawing, "defaultThickness" )]
    [InlineData( "longest wait", "session", "autosaveSeconds" )]
    [InlineData( "lightest pressure", "tablet", "minimumWidth" )]
    [InlineData( "keeping drawings", "session", null )]
    public void EnglishMetadataRemainsSearchableWhenTheSelectedMetadataIsChinese( string query, string section, string? key )
    {
        var results = SettingsSearch.Find( new AppConfig( ), query, ChineseSettings( ) );
        Assert.Contains( results.SelectMany( group => group.Results ), result =>
            result.Section == section && (key is null ? result.Kind == SearchKind.Section : result.Key == key) );
    }

    [Theory]
    [InlineData( "font" )]
    [InlineData( "stroke width" )]
    [InlineData( "board" )]
    [InlineData( "default thickness" )]
    public void EnglishQueriesKeepCanonicalResultsAndRanking( string query )
    {
        var config = new AppConfig( );
        var english = SettingsSearch.Find( config, query, ConfiguratorText.English );
        var chinese = SettingsSearch.Find( config, query, ChineseSettings( ) );
        var expected = english
            .SelectMany( group => group.Results )
            .Select( result => (result.Section, result.Kind, result.Key) );

        var actual = chinese
            .SelectMany( group => group.Results )
            .Select( result => (result.Section, result.Kind, result.Key) );

        Assert.NotEmpty( expected );
        Assert.Equal( expected, actual );
    }

    private static ConfiguratorText ChineseSettings( ) =>
        ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );

    private static bool IsMetadataRow( string section, string key ) =>
        ConfiguratorSettings.HasRow( section, key ) && ToolbarLayoutSettings.IsGenericRow( section, key ) &&
        !(section == RenderProfileNames.Section && key == RenderProfileNames.ProfilesKey);

    private static string PageTitle( string section, ConfiguratorText text ) => section switch
    {
        // These pages own their headings outside the metadata table.
        ConfiguratorSections.Keybindings => text.Keybindings.Title,
        ConfiguratorSections.Background => text.Background.Title,
        _ => SettingsCatalog.Title( section, text )
    };

    private static void AssertSectionDescription( PresetsTestHost host, string section, ConfiguratorText text )
    {
        var description = section == ConfiguratorSections.WhatsNew
            ? text.WhatsNew.Version( BuildInfo.Parse( CompanionLaunch.OwnBuild ).Version )
            : SettingsCatalog.SectionDescription( section, text );
        var blocks = host.Window
            .GetVisualDescendants( )
            .OfType<TextBlock>( );
        Assert.Contains( blocks, block => block.Text == description );
    }

    private static void AssertRow( PresetsTestHost host, string section, string key, ConfiguratorText text )
    {
        var metadata = SettingsCatalog.Setting( section, key, text );
        var label = metadata.Label ?? SettingsCatalog.Caption( key, text );
        var identity = FieldNames.Of( section, key );
        var anchor = section == RenderProfileNames.Section ? identity : FieldNames.Reset( identity );
        var field = host.Find<Control>( anchor );
        var row = field
            .GetVisualAncestors( )
            .OfType<Border>( )
            .First( border => border.Child is AdaptiveRow );

        var controls = row
            .GetVisualDescendants( )
            .OfType<Control>( )
            .ToArray( );

        var blocks = controls.OfType<TextBlock>( );
        Assert.Contains( blocks, block => block.Text == label );

        // A number's row states its range after the description.
        Assert.Contains( blocks, block => block.Text?.StartsWith( metadata.Description, StringComparison.Ordinal ) == true );
        Assert.Contains( controls, control => IsNamed( control, label ) );
    }

    /// <summary>A colour's or a font's name says its value after the label.</summary>
    private static bool IsNamed( Control control, string label )
    {
        var name = AutomationProperties.GetName( control );

        return name == label || name?.StartsWith( label + "，", StringComparison.Ordinal ) == true;
    }

    private static void AssertLayoutRows( PresetsTestHost host, ConfiguratorText text )
    {
        foreach ( var setting in ToolbarLayoutSettings.Rows )
        {
            // Grid labels belong to ToolbarLayoutsText; their help text belongs to this task's Settings metadata.
            var label = host.Find<Button>( ToolbarNames.LayoutRow( setting.Key ) );
            var blocks = label
                .GetVisualDescendants( )
                .OfType<TextBlock>( );
            Assert.Contains( blocks, block => block.Text == text.ToolbarLayouts.Settings[setting.Setting] );
            Assert.Equal( text.Settings.Setting( "toolbar", setting.Key ).Description, AutomationProperties.GetHelpText( label ) );
        }
    }

    private static string RenderedText( TextBlock block )
    {
        if ( block.Text is { } text )
        {
            return text;
        }

        var runs = block.Inlines!
            .OfType<Run>( )
            .Select( run => run.Text );

        return string.Concat( runs );
    }
}
