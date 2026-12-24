using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The generated pages' controls: the edits they make to the document, and what the window lends the pages it generates.</summary>
public sealed partial class EditorWindow
{
    /// <summary>The tabs and unfolded cards of the generated pages, which rebuilds and language switches keep.</summary>
    private readonly PageMemory _pageMemory = new( );

    /// <summary>What a generated page borrows from the window, in the words of the current build.</summary>
    private GeneratedPageHost PageHost( ) => new( _text, CreatePageField, Changer, _session.EndEdit,
        ( section, key ) => ResetSetting( section, key ), ResetPage, ( ) => Snapshot, _quiet, _page, _pageMemory, DrawingPreview, AddAfterCard,
        AddBelowCards, SettingSupported, DescribeSection, DescribePageSetting );

    private string? DescribePageSetting( string section, string key, JsonNode? value )
    {
        if ( section == ToolbarLayoutSettings.Section && ToolbarLayoutSettings.Rows.FirstOrDefault( row => row.Key == key ) is { } layoutRow )
        {
            return ToolbarLayoutsCard.Describe( layoutRow, value, _session.Document.Config.Toolbar, _text );
        }

        if ( ConfiguratorSettings.IsMonitorsCard( section, key ) )
        {
            return MonitorsCard.Describe( value, _text.Editor );
        }

        return null;
    }

    private string DescribeSection( string section ) =>
        (_platform.WindowsPreview ? WindowsPreviewSettings.SectionDescription( section, _text ) : null) ?? SettingsCatalog.SectionDescription( section, _text );

    private FieldParts CreatePageField( FieldContext context )
    {
        var field = WithChromePreview( context, Create( context ) );

        return _platform.WindowsPreview && WindowsPreviewSettings.SettingHelp( context.Section, context.Key, _text.Editor ) is { } description
            ? field with { Description = description }
            : field;
    }

    /// <summary>The generated page of a section, or the generated rows its own page shows, when the current build has them.</summary>
    private GeneratedSettingsPage? Generated( string section ) => _pages.GetValueOrDefault( section )?.Rows;

    /// <summary>The generated pages and rows of the current build, in the order they were built.</summary>
    private IEnumerable<GeneratedSettingsPage> GeneratedPages => _pages.Values.Select( page => page.Rows ).OfType<GeneratedSettingsPage>( );

    /// <summary>
    /// The edit a control makes: it writes the value into the draft, unless the controls are being brought up to date, or the document has
    /// taken new content from the file or a later build has replaced the control since it was made.
    /// </summary>
    private Action<JsonNode?> Changer( string section, string key )
    {
        var current = _session.CurrentBuild( );

        return edited =>
        {
            // Avalonia reports a text box's text a moment after code sets it, so a control can report after its content was replaced, as
            // the controls of a page shown before the load report the defaults after it. Such a control no longer shows the draft, and
            // flags such as the quiet update cannot tell its late report from typing. The document counts its loads in the step that replaces
            // the content, so no report can slip in between the load and the rebuild that follows it.
            if ( !current( ) )
            {
                return;
            }

            // A value the draft already holds writes nothing. A text box reports its text again a moment after a rebuild, and that edit would
            // refresh every control over the raw drafts a language switch has just restored.
            if ( !_quiet.IsRunning && !JsonNode.DeepEquals( Current( section, key ), edited ) )
            {
                Edit( section, key, edited );
            }
        };
    }

    private JsonNode? Current( string section, string key ) => Snapshot.Value( section, key );

    private Control Field( string section, string key, JsonNode? value, Type type, string? unit ) =>
        BasicFields.For( section, key, value, type, unit, Changer( section, key ), _text, _formatCulture );

    /// <summary>Writes one setting into the draft through the session, then brings the controls and the status up to date.</summary>
    private void Edit( string section, string key, JsonNode? edited )
    {
        _session.Edit( section, key, edited );

        // The edited control shows the draft's value even when normalizing left the draft as it was, as a clamped number does.
        RefreshControls( );
        Generated( section )?.RefreshField( key );
        RefreshStatusSoon( );
    }

    /// <summary>Writes one toolbar setting that is not part of a grid into the draft, unless the controls are being brought up to date.</summary>
    private void EditToolbar( string key, JsonNode? edited )
    {
        if ( !_quiet.IsRunning )
        {
            Edit( LocalNames.Toolbar, key, edited );
        }
    }

    /// <summary>Applies an edit to the toolbar settings of the draft, through the document's update path.</summary>
    private void EditToolbarConfig( Func<ToolbarConfig, ToolbarConfig> change )
    {
        _session.Document.Update( config => config with { Toolbar = change( config.Toolbar ) } );
        RefreshAfterEdit( );
    }

    /// <summary>A drag on the toolbar's preview: both fractions in one edit, so the sliders and every screen follow at once.</summary>
    private void MoveToolbar( float x, float y )
    {
        if ( !_quiet.IsRunning )
        {
            EditToolbarConfig( toolbar => toolbar with { PositionX = x, PositionY = y } );
        }
    }
}

file static class LocalNames
{
    internal const string Toolbar = "toolbar";
}
