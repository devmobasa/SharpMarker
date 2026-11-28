using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    private static void AddStampControls( List<Widget> items, Shape? primary, ToolSettings tools, IToolbarStylesContext app )
    {
        var stamp = StampChoices.GlyphOf( primary );
        if ( stamp is null && (primary is not null || tools.CurrentTool != Tool.Stamp) )
        {
            return;
        }

        var captions = app.UiText.Domain;
        var size = StampChoices.SizeOf( primary ) ?? tools.StampSize;
        items.Add( new Button( StampNames.Pane, StampNames.OpenMenu )
        {
            Label = captions.StampGlyphs[stamp ?? tools.StampGlyph],
            Opens = true,
            PreferredWidth = 112
        } );

        items.Add( new Slider( DomainTokens.DrawingPropertyNames.StampSize, DomainTokens.DrawingPropertyNames.StampSize, size, StampLimits.MinimumSize,
            StampLimits.MaximumSize )
        { Label = captions.Size, PreferredWidth = 132, Snap = 1, WheelStep = 1 } );
    }
}

internal sealed partial class ToolbarPopupSurface
{
    private static StampGlyph? StampGlyphOf( string command )
    {
        if ( !command.StartsWith( StampNames.ChoosePrefix, StringComparison.Ordinal ) )
        {
            return null;
        }

        return StampChoices.Parse( command[StampNames.ChoosePrefix.Length..] );
    }

    /// <summary>The rows of a pane that stands on its own, without the shared panes' footer; false for those.</summary>
    private bool TryAddStandaloneRows( List<Widget> rows )
    {
        if ( ChromeMenuNames.IsPane( _pane ) )
        {
            AddChromeRows( rows );

            return true;
        }

        if ( _pane != StampNames.Pane )
        {
            return false;
        }

        AddStampRows( rows );

        return true;
    }

    private void AddStampRows( List<Widget> rows )
    {
        var current = StampChoices.GlyphOf( App.PrimaryShape ) ?? App.Session.Tools.StampGlyph;
        foreach ( var glyph in Enum.GetValues<StampGlyph>( ) )
        {
            var id = StampNames.ChoosePrefix + glyph;
            rows.Add( new Toggle( id, id, glyph == current ) { Label = App.UiText.Domain.StampGlyphs[glyph], Look = WidgetLook.Check } );
        }
    }
}
