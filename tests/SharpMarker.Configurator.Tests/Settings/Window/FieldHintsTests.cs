using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>A box says what it takes: every number its range, and every text that the configuration would replace why it does.</summary>
public sealed class FieldHintsTests( ITestOutputHelper output )
{
    private static readonly ConfiguratorText Chinese = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );

    /// <summary>Texts that some setting cannot take; "{" is no label and no language, and the last is too long for both.</summary>
    private static readonly string[] BadTexts = ["", "   ", "{", "-eng", "eng++deu", new( 'a', 1025 )];

    /// <summary>The capture file names, whose example below the box says what is wrong.</summary>
    private static readonly string[] Examples = ["capture_filenameTemplate", "capture_pdfFilenameTemplate"];

    [AvaloniaFact]
    public Task EveryTextTheConfigurationReplacesShowsWhy( ) => SettingsWindowTests.With( ( window, _, _ ) =>
    {
        var replaced = new HashSet<string>( );
        foreach ( var section in SettingsJson.Sections.Where( section => section != "schemaVersion" ) )
        {
            EditorTests.SelectSection( window, section );
            EditorTests.ForEachTab( window, section, _ =>
            {
                foreach ( var box in TextBoxes( window, section ).Where( box => box.IsEffectivelyVisible ) )
                {
                    replaced.UnionWith( BadTexts
                        .Where( bad => IsReplaced( section, box.Name![(section.Length + 1)..], bad ) )
                        .Select( bad => AssertSaysWhy( window, box, bad ) ) );
                }
            } );
        }

        output.WriteLine( string.Join( ", ", replaced.Order( StringComparer.Ordinal ) ) );
        Assert.Superset( new HashSet<string>( [.. Examples, "capture_ocrLanguages", "capture_screenshotDirectory", "pdf_labelTemplate"] ), replaced );

        return Task.CompletedTask;
    } );

    [AvaloniaFact]
    public Task TheProblemGoesOnceTheTextIsValid( ) => SettingsWindowTests.With( ( window, document, _ ) =>
    {
        var box = AboutWindowTests.Find<TextBox>( window, "pdf_labelTemplate" );
        var note = AboutWindowTests.Find<TextBlock>( window, "pdf_labelTemplate" + FieldHints.ProblemSuffix );
        Assert.False( note.IsVisible );

        Assert.True( box.Focus( ) );
        SettingsWindowTests.Type( box, "{board_name" );
        Assert.True( note.IsVisible );
        Assert.Equal( PdfLabelTemplate.Default, document.Config.Pdf.LabelTemplate );

        SettingsWindowTests.Type( box, "{board_name} {{draft}}" );
        Assert.False( note.IsVisible );
        Assert.Equal( "{board_name} {{draft}}", document.Config.Pdf.LabelTemplate );

        return Task.CompletedTask;
    }, section: "pdf" );

    [AvaloniaFact]
    public Task AStyleNumberThatIsNoneSaysTheLastOneStays( ) => SettingsWindowTests.With( ( window, document, _ ) =>
    {
        var size = document.Config.Overlay.HelpFontSize;
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "overlay_helpFontSize" ), "14px" );

        Assert.Equal( "Enter a number, such as 14 or 14.5. The last valid number stays in use.",
            AboutWindowTests.Find<TextBlock>( window, "overlay_helpFontSize" + FieldHints.ProblemSuffix ).Text );
        Assert.Equal( size, document.Config.Overlay.HelpFontSize );

        return Task.CompletedTask;
    }, section: "overlay" );

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public Task EveryNumberRowStatesItsRange( bool chinese ) => SettingsWindowTests.WithText(
        chinese ? Chinese : ConfiguratorText.English, ( window, _, _ ) =>
        {
            var numbers = 0;
            foreach ( var section in SettingsJson.Sections.Where( section => section != "schemaVersion" ) )
            {
                EditorTests.SelectSection( window, section );
                foreach ( var number in window.GetLogicalDescendants( ).OfType<NumericUpDown>( ).Where( number => IsRow( number, section ) ) )
                {
                    var bound = number.Maximum == int.MaxValue ? $"{number.Minimum:0.####}" : $"{number.Minimum:0.####}–{number.Maximum:0.####}";
                    var row = number.GetLogicalAncestors( ).OfType<Grid>( ).First( grid => grid.GetLogicalDescendants( ).OfType<TextBlock>( ).Any( ) );
                    var texts = row.GetLogicalDescendants( ).OfType<TextBlock>( ).Select( text => text.Text ?? "" );
                    Assert.True( texts.Any( text => text.Contains( bound, StringComparison.Ordinal ) ), number.Name + " does not state " + bound );
                    numbers++;
                }
            }

            output.WriteLine( numbers + " number rows" );
            Assert.True( numbers > 30 );

            return Task.CompletedTask;
        } );

    [Fact]
    public void TheLabelRowListsEveryPlaceholder( )
    {
        foreach ( var text in new[] { ConfiguratorText.English, Chinese } )
        {
            var description = SettingsCatalog.Setting( "pdf", "labelTemplate", text ).Description;

            Assert.Equal( 10, PdfLabelTemplate.Placeholders.Length );
            Assert.All( PdfLabelTemplate.Placeholders, placeholder => Assert.Contains( placeholder, description, StringComparison.Ordinal ) );
            Assert.Contains( "{{", description, StringComparison.Ordinal );
        }
    }

    private static string AssertSaysWhy( Window window, TextBox box, string bad )
    {
        Assert.True( box.Focus( ), box.Name );
        SettingsWindowTests.Type( box, bad );
        var name = box.Name + (Examples.Contains( box.Name ) ? "_example" : FieldHints.ProblemSuffix);
        var note = AboutWindowTests.Find<TextBlock>( window, name );
        Assert.True( note is { IsEffectivelyVisible: true, Text.Length: > 0 }, box.Name + " takes '" + bad + "' in silence" );

        return box.Name!;
    }

    private static TextBox[] TextBoxes( Window window, string section ) =>
    [
        .. window
            .GetLogicalDescendants( )
            .OfType<TextBox>( )
            .Where( box => IsRow( box, section ) && !box.AcceptsReturn )
    ];

    private static bool IsRow( Control control, string section ) => control.Name is { } name &&
        name.StartsWith( section + "_", StringComparison.Ordinal ) &&
        SettingsJson
            .Serialize( new AppConfig( ), section )
            .ContainsKey( name[(section.Length + 1)..] );

    /// <summary>Whether normalizing puts another text in the place of this one, which is more than trimming it or leaving an optional one out.</summary>
    private static bool IsReplaced( string section, string key, string text )
    {
        var settings = SettingsJson.Serialize( new AppConfig( ), section );
        if ( settings[key] is not JsonValue value || value.GetValueKind( ) != JsonValueKind.String )
        {
            return false;
        }

        settings[key] = text;
        var kept = SettingsJson.Serialize( SettingsJson.With( new AppConfig( ), section, settings ).Normalize( ), section )[key];

        return kept is not null && kept.GetValue<string>( ) != text.Trim( ) && kept.GetValue<string>( ) != text;
    }
}
