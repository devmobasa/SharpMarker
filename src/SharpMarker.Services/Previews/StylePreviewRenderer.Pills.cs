using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    private (AppConfig Draft, ChromePreviewKind Kind, Size2 Size, string Language)? _pillBasis;

    private ImmutableArray<DisplayNode> _pillNodes = [];

    /// <summary>The real overlay surfaces build the preview; Settings only consumes the resulting pixels.</summary>
    private ImmutableArray<DisplayNode> PillNodes( AppConfig draft, ChromePreviewKind kind, int width, int height, ChromePreviewText selected )
    {
        var text = selected.Snapshot;
        var basis = (draft, kind, new Size2( width, height ), text.Language);
        if ( _pillBasis == basis )
        {
            return _pillNodes;
        }

        _pillBasis = basis;
        var config = draft with
        {
            Overlay = draft.Overlay with { ShowStatusBar = true, ShowZoomPill = kind == ChromePreviewKind.ZoomPill, ShowFloatingBadge = false },
            Toolbar = draft.Toolbar with { Enabled = false, Visible = false },
            InputHud = draft.InputHud with { Enabled = false }
        };
        var app = new InteractionController( config, TimeProvider.System, _text, basis.Item3, uiText: text );
        if ( kind == ChromePreviewKind.ZoomPill )
        {
            app.Execute( CommandNames.ZoomIn );
        }

        _pillNodes = app
            .Build( )
            .Where( node => IsPreviewPill( node, kind ) )
            .ToImmutableArray( );

        return _pillNodes;
    }

    private static bool IsPreviewPill( DisplayNode node, ChromePreviewKind kind ) => kind == ChromePreviewKind.StatusBar
        ? node.Payload is StatusVisual
        : node.Key.Owner.StartsWith( ZoomPillNames.Surface, StringComparison.Ordinal );
}
