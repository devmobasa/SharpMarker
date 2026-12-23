using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>Writes the text a window or control shows, one row for each value - titles, texts, captions, placeholders, tooltips and accessible names.</summary>
internal static class SettingsTextCapture
{
    internal static void Capture( StringBuilder rows, string scope, Window window, string root )
    {
        PrepareFrame( window );
        var values = new HashSet<string>( StringComparer.Ordinal ) { "Title | " + window.Title };
        foreach ( var control in window.GetVisualDescendants( ).OfType<Control>( ) )
        {
            if ( !control.IsEffectivelyVisible )
            {
                continue;
            }

            Add( values, "Text", CaptureText( control ) );
            Add( values, "Content", control is ContentControl { Content: string content } ? content : null );
            Add( values, "Placeholder", control is TextBox box ? box.PlaceholderText : null );
            Add( values, "Tooltip", ToolTip.GetTip( control ) as string );
            Add( values, "Name", AutomationProperties.GetName( control ) );
            Add( values, "Help", AutomationProperties.GetHelpText( control ) );
        }

        foreach ( var value in values.Order( StringComparer.Ordinal ) )
        {
            var normalized = root.Length > 0 ? value.Replace( root, "<config>", StringComparison.Ordinal ) : value;
            rows.AppendLine( (scope + " | " + normalized).TrimEnd( ) );
        }
    }

    internal static void ExtraControl( StringBuilder rows, string scope, Control root, string path )
    {
        var values = new HashSet<string>( StringComparer.Ordinal );
        AddValues( values, root );

        WriteValues( rows, scope, values, path );
    }

    private static string? CaptureText( Control control )
    {
        if ( control is not TextBlock text )
        {
            return null;
        }

        if ( control.Name?.EndsWith( "_example", StringComparison.Ordinal ) == true && text.Text is { } example )
        {
            return Regex.Replace( example, @"\d{4}-\d{2}-\d{2}_\d{6}", "<date>_<time>", RegexOptions.CultureInvariant );
        }

        return text.Text;
    }

    private static void PrepareFrame( Window window )
    {
        window.UpdateLayout( );
        // Accessible image descriptions come from the frame, so capture after pending render callbacks.
        Dispatcher.UIThread.RunJobs( DispatcherPriority.Render );
    }

    private static void Add( HashSet<string> values, string kind, string? value )
    {
        if ( !string.IsNullOrWhiteSpace( value ) )
        {
            values.Add( kind + " | " + value.Replace( "\r", "", StringComparison.Ordinal ).Replace( "\n", " / ", StringComparison.Ordinal ).TrimEnd( ) );
        }
    }

    /// <summary>The texts, captions, placeholders, tooltips and accessible names that show in a control and below it.</summary>
    private static void AddValues( HashSet<string> values, Control root )
    {
        foreach ( var control in root.GetSelfAndVisualDescendants( ).OfType<Control>( ).Where( control => control.IsEffectivelyVisible ) )
        {
            Add( values, "Text", CaptureText( control ) );
            Add( values, "Content", control is ContentControl { Content: string text } ? text : null );
            Add( values, "Placeholder", control is TextBox box ? box.PlaceholderText : null );
            Add( values, "Tooltip", ToolTip.GetTip( control ) as string );
            Add( values, "Name", AutomationProperties.GetName( control ) );
            Add( values, "Help", AutomationProperties.GetHelpText( control ) );
        }
    }

    private static void WriteValues( StringBuilder rows, string scope, HashSet<string> values, string path )
    {
        foreach ( var value in values.Order( StringComparer.Ordinal ) )
        {
            var normalized = path.Length == 0 ? value : value.Replace( path, "<config>", StringComparison.Ordinal );
            rows.Append( (scope + " | " + normalized).TrimEnd( ) + '\n' );
        }
    }
}
