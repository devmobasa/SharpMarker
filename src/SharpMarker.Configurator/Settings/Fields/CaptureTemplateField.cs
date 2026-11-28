using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Services.Capture;

namespace SharpMarker.Configurator;

/// <summary>A capture filename template: its text box, and below it the file a capture would be saved as now, or what is wrong.</summary>
internal static class CaptureTemplateField
{
    /// <param name="capture">The capture settings of the draft, whose folder and format the example uses.</param>
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<CaptureConfig> capture, bool windowsPreview = false )
    {
        var box = BasicFields.Text( context.Key, context.Value, context.Change, text );
        var example = SettingsLayout.Note( "" );
        example.Name = context.Name + LocalNames.ExampleSuffix;
        void ShowExample( )
        {
            var template = box.Text ?? "";
            if ( string.IsNullOrWhiteSpace( template ) )
            {
                example.Text = text.Editor.EmptyFilenameTemplate;
                example.Foreground = CompanionTheme.Brushes.Danger.Foreground;

                return;
            }

            var unknown = CaptureFilename.UnknownPlaceholder( template );
            var config = capture( );
            var name = new CaptureName( text.Editor.ExamplePage, text.Editor.ExampleBoard, text.Editor.ExamplePage );
            var filename = CaptureFilename.Format( template, name, DateTimeOffset.Now );
            var extension = context.Key == LocalNames.PdfTemplate ? LocalNames.Pdf :
                windowsPreview ? SharpMarker.Services.TokenNames.Png : config.Format;
            var suggested = filename + "." + extension;
            var path = windowsPreview ? suggested : Path.Combine( config.ScreenshotDirectory, suggested );
            example.Text = unknown is null ? text.Editor.SavesAs( path ) : text.Editor.UnknownPlaceholder( unknown );
            example.Foreground = unknown is null ? CompanionTheme.Brushes.TextMuted : CompanionTheme.Brushes.Danger.Foreground;
        }

        box.TextChanged += ( _, _ ) => ShowExample( );
        ShowExample( );

        return new( box, box, value =>
        {
            if ( !box.IsFocused )
            {
                box.Text = value?.GetValue<string>( ) ?? "";
            }

            ShowExample( );
        }, Below: example );
    }
}

file static class LocalNames
{
    internal const string ExampleSuffix = "_example";

    internal const string PdfTemplate = "pdfFilenameTemplate";

    internal const string Pdf = "pdf";
}
