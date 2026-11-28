using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Painting follows model bounds, including picker fractions and the slider's raw pointer ratio.</summary>
internal sealed partial class ChromePainter : IDisposable
{
    private readonly ChromeContext _context;

    private readonly RadialMenuPainter _radial;

    private readonly ThrusterPainter _thrusters;

    private readonly ReviewPainter _review;

    private readonly RegionScrimPainter _regions;

    private readonly PresentationPainter _presentation;

    private readonly FindPainter _find;

    private readonly ToolPreviewPainter _toolPreview;

    private readonly TourCardPainter _tour;

    private readonly StatusPainter _status;

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private readonly SKPaint _chipLayer = new( );

    internal ChromePainter( SkiaTextLayoutEngine text )
    {
        _context = new( text );
        _radial = new( _context );
        _thrusters = new( _context );
        _review = new( _context );
        _regions = new( _context );
        _presentation = new( _context );
        _find = new( _context );
        _toolPreview = new( _context );
        _tour = new( _context );
        _status = new( _context );
    }

    /// <summary>The colour profile the drawing is shown in: chrome keeps its own colours, but the text caret follows its text.</summary>
    internal InkColors Colors { get; set; } = InkColors.AsDrawn;

    /// <summary>The background as shown, which the caret's text colour is shown over.</summary>
    internal Backdrop Shown { get; set; } = Backdrop.Live;

    /// <summary>The chrome is painted in its light palette, as <c>ui.theme</c> asks, or else in its dark one.</summary>
    internal bool Light
    {
        get => _context.Light;
        set => _context.Light = value;
    }

    private SKColor Panel => _context.Panel;

    private SKColor Accent => _context.Accent;

    private SKColor AccentText => _context.AccentText;

    internal bool SetAccent( Rgba? color ) => _context.SetAccent( color );

    /// <summary>Keeps the capture a frame's review shows, decoded once, or lets it go when no review shows.</summary>
    internal void RetainReview( ReadOnlyMemory<byte>? bytes ) => _review.Retain( bytes );

    private static readonly SKPathEffect FrameDash = SKPathEffect.CreateDash( [5, 4], 0 );

    public void Dispose( )
    {
        _context.Dispose( );
        _radial.Dispose( );
        _thrusters.Dispose( );
        _review.Dispose( );
        _regions.Dispose( );
        _presentation.Dispose( );
        _find.Dispose( );
        _toolPreview.Dispose( );
        _tour.Dispose( );
        _status.Dispose( );
        _checkTick.Dispose( );
        _wheels.Dispose( );
        _chipLayer.Dispose( );
        _paint.Dispose( );
    }
}
