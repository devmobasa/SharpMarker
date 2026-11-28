using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A palette row's label with the parts the query matched emphasised as Settings search emphasises them: semi-bold, in the accent's light
/// tint that menu checks use, which reads on the panel and on its hover plate. The pieces come with the row, so hovering it lays out and
/// allocates nothing new.
/// </summary>
internal sealed partial class ChromePainter
{
    /// <summary>
    /// Draws <paramref name="runs"/> on the plain label's baseline and reports whether it did. A label too long for its box is left to the
    /// plain painter, which shortens it with an ellipsis: cutting the pieces could hide what matched.
    /// </summary>
    private bool TryDrawEmphasised( SKCanvas canvas, ImmutableArray<LabelRun> runs, string label, SKRect box, SKColor ink, bool enabled )
    {
        if ( runs.IsDefaultOrEmpty || RunsWidth( runs ) > box.Width )
        {
            return false;
        }

        var line = _context.TextEngine.Layout( label, _context.Style( LocalSizes.Label, LocalSizes.Regular ), null, _context.Language );
        var baseline = box.MidY - line.Size.Height / 2 + FirstBaseline( line );
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( box );
        _paint.Style = SKPaintStyle.Fill;
        var x = box.Left;
        foreach ( var run in runs )
        {
            var style = RunStyle( run );
            var layout = _context.TextEngine.Layout( run.Text, style, null, _context.Language );
            _paint.Color = _context.HelpInk( run.Emphasised && enabled ? LinkInk : ink );
            _context.TextEngine.Draw( canvas, run.Text, style, null, new( x, baseline - FirstBaseline( layout ) ), _paint, _context.Language );
            x += layout.Size.Width;
        }

        return true;
    }

    private float RunsWidth( ImmutableArray<LabelRun> runs )
    {
        var width = 0f;
        foreach ( var run in runs )
        {
            width += _context.TextEngine
                .Layout( run.Text, RunStyle( run ), null, _context.Language ).Size.Width;
        }

        return width;
    }

    private TextStyle RunStyle( LabelRun run ) => _context.Style( LocalSizes.Label, run.Emphasised ? LocalSizes.SemiBold : LocalSizes.Regular );

    private static float FirstBaseline( TextLayout layout ) => layout.Lines.IsDefaultOrEmpty ? layout.Size.Height : layout.Lines[0].Baseline;
}

file static class LocalSizes
{
    /// <summary>A menu row's label size, as the plain painter draws it.</summary>
    internal const float Label = 13;

    internal const int Regular = 400;

    internal const int SemiBold = 600;
}
