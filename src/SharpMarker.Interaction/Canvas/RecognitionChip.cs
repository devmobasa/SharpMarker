using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

/// <summary>A dark pill with a label, at an opacity so it can fade: the shape and text recognition chips and the input HUD's chips.</summary>
public sealed record ChipVisual( string Label, float Opacity )
{
    public float FontSize { get; init; } = LocalNames.DefaultChipFontSize;
}

internal sealed class RecognitionChip( IRecognitionChipContext app, Shape shape )
{
    private const double FadesFromMs = 1100;

    private const double GoneMs = 1500;

    private readonly SceneHistory _history = app.Session.Histories[app.Scene.Id];

    private readonly SceneId _scene = app.Scene.Id;

    /// <summary>A wake when the fade begins, then each frame of the fade, and one more as the chip goes.</summary>
    private readonly FrameSchedule _frames = new( app.Clock, app.Clock.Timestamp, FadesFromMs );

    /// <summary>A snapped chip stays opaque until it goes, even if motion returns before then.</summary>
    private bool _still;

    /// <summary>The chip is for this scene as it was when the shape was recognized; an undo or a scene change hides it at once.</summary>
    private bool Current => app.Scene.Id == _scene && ReferenceEquals( _history, app.Session.Histories[app.Scene.Id] );

    private double Elapsed => _frames.Elapsed( app.Clock.Timestamp );

    internal bool Visible => Current && Elapsed < GoneMs;

    /// <summary>Still asks for its last frame once its time is up, so that the frame which removes it is painted.</summary>
    internal long? NextDeadline => Current ? _frames.Due : null;

    internal void Tick( long now )
    {
        _still |= app.MotionReduced;
        if ( !_still && !_frames.Reached( now ) )
        {
            return;
        }

        _frames.WakeAt( NextWake( _frames.Elapsed( now ) ) );
    }

    /// <summary>Each frame of the fade until the chip goes; with reduced motion only the moment it goes, as it stays opaque until then.</summary>
    private double? NextWake( double elapsed )
    {
        if ( elapsed >= GoneMs )
        {
            return null;
        }

        return _still ? GoneMs : FrameSchedule.NextFrame( elapsed, GoneMs );
    }

    internal void Build( DisplayListBuilder builder )
    {
        if ( !Visible )
        {
            return;
        }

        var kind = app.Kinds.For( shape );
        var world = app.Kinds.WorldBounds( shape, app.ShapeContext );
        var box = Rect2.FromPoints( app.Viewport.ToScreen( new Point2( world.Left, world.Top ) ),
            app.Viewport.ToScreen( new Point2( world.Right, world.Bottom ) ) );

        var name = kind.TypeName switch
        {
            DomainTokens.DrawingKindNames.Ellipse => Math.Abs( world.Width - world.Height ) < 0.01 ? app.UiText.Canvas.Circle : app.UiText.Canvas.Ellipse,
            DomainTokens.DrawingKindNames.Line => app.UiText.Canvas.Line,
            DomainTokens.DrawingKindNames.Rectangle => app.UiText.Canvas.Rectangle,
            _ => app.UiText.Canvas.Triangle
        };

        var label = app.UiText.Canvas.Recognized( name, app.UndoHint );
        var width = Math.Min( app.Viewport.Size.Width - 8, 12 + label.Length * 7 );
        var left = Math.Clamp( box.Center.X - width / 2, 4, Math.Max( 4, app.Viewport.Size.Width - width - 4 ) );
        var top = box.Bottom + 6;
        if ( top + 22 > app.Viewport.Size.Height - 36 )
        {
            top = Math.Max( 4, box.Top - 28 );
        }

        _still |= app.MotionReduced;
        var opacity = _still ? 1 : Math.Clamp( ( float ) ((GoneMs - Elapsed) / (GoneMs - FadesFromMs)), 0, 1 );
        builder.Add( new( new( NodeLayer.Presentation, LocalNames.RecognitionChip, 0 ), new( left, top, left + width, top + 22 ), NodeSpace.Screen,
            new ChipVisual( label, opacity ) ) );
    }
}

file static class LocalNames
{
    internal const float DefaultChipFontSize = 13;




    internal const string RecognitionChip = "recognition-chip";


}
