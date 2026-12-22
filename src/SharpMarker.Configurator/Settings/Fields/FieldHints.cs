using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What a generated row says about the values its box takes: a number states its range in the description, and a text the configuration
/// would replace says so below the box while it is there.
/// </summary>
internal static class FieldHints
{
    internal const string ProblemSuffix = "_problem";

    internal static FieldParts Add( FieldParts parts, FieldContext context, string description, ConfiguratorText text )
    {
        if ( parts.Primary is NumericUpDown number )
        {
            return parts with { Description = WithRange( parts.Description ?? description, number, text.Editor ) };
        }

        if ( parts.Primary is TextBox box && CheckOf( context, text.Editor ) is { } problem )
        {
            return WithProblem( parts, context, box, problem );
        }

        return parts;
    }

    private static string WithRange( string description, NumericUpDown number, EditorText text )
    {
        if ( number.Maximum == int.MaxValue )
        {
            return text.DescriptionWithMinimum( description, SettingRangeText.Of( number.Minimum ) );
        }

        var range = SettingRangeText.Of( number.Minimum, number.Maximum );

        return description.Contains( range, StringComparison.Ordinal ) ? description : text.DescriptionWithRange( description, range );
    }

    /// <summary>What says why the configuration cannot take a text, or nothing for one it can; none for a setting that takes every text.</summary>
    private static Func<string, string?>? CheckOf( FieldContext context, EditorText text )
    {
        if ( context.Type == typeof( float ) )
        {
            return value => ChromeStyleFields.TryNumber( value, out _ ) ? null : text.NumberProblem;
        }

        var fallback = context.Default is JsonValue shipped ? shipped.ToString( ) : "";

        return (context.Section, context.Key) switch
        {
            (SettingsCatalogNames.Capture, LocalNames.ScreenshotDirectory ) => value => string.IsNullOrWhiteSpace( value )
                ? text.EmptyTextProblem( fallback )
                : null,
            (SettingsCatalogNames.Capture, LocalNames.OcrLanguages ) => value => CaptureConfig.ValidOcrLanguages( value )
                ? null
                : text.OcrLanguagesProblem( fallback ),
            (SettingsCatalogNames.Pdf, LocalNames.LabelTemplate ) => value => PdfLabelTemplate.Valid( value ) ? null : text.LabelTemplateProblem,
            _ => null
        };
    }

    private static FieldParts WithProblem( FieldParts parts, FieldContext context, TextBox box, Func<string, string?> check )
    {
        var note = SettingsLayout.Note( "" );
        note.Name = context.Name + ProblemSuffix;
        note.Foreground = CompanionTheme.Brushes.Danger.Foreground;
        void ShowProblem( )
        {
            var problem = check( box.Text ?? "" );
            note.Text = problem;
            note.IsVisible = problem is not null;
        }

        box.TextChanged += ( _, _ ) => ShowProblem( );
        ShowProblem( );
        Control below = parts.Below is { } others ? new StackPanel { Spacing = CompanionTheme.Unit, Children = { note, others } } : note;

        return parts with { Below = below };
    }
}

file static class LocalNames
{
    internal const string LabelTemplate = "labelTemplate";

    internal const string OcrLanguages = "ocrLanguages";

    internal const string ScreenshotDirectory = "screenshotDirectory";
}
