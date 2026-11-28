using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using SkiaSharp;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    private SKBitmap? _chromeTarget;

    private byte[] _chromePixels = [];

    private Rgba _chromePen;

    private AppConfig? _chromeDraft;

    private StylePreviewText? _chromeText;

    private (int Width, int Height) _chromeSize;

    private ImmutableArray<DisplayNode> _chromeBackground;

    private SKBitmap ChromeTarget( int width, int height )
    {
        if ( _chromeTarget is null || _chromeTarget.Width != width || _chromeTarget.Height != height )
        {
            ReleaseChromeTarget( );
            _chromeTarget = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
            _chromePixels = new byte[_chromeTarget.ByteCount];
        }

        return _chromeTarget;
    }

    private ImmutableArray<DisplayNode> CachedBackgroundNodes( AppConfig draft, int width, int height, StylePreviewText text )
    {
        if ( !Equals( _chromeDraft, draft ) || !ReferenceEquals( _chromeText, text ) || _chromeSize != (width, height) )
        {
            _chromeBackground = BackgroundNodes( draft, width, height, text );
            _chromePen = SessionDefaults.DefaultTools( draft ).StyleFor( Tool.Pen ).Stroke;
            _chromeDraft = draft;
            _chromeText = text;
            _chromeSize = (width, height);
        }

        return _chromeBackground;
    }

    private void ReleaseChromeTarget( )
    {
        if ( _chromeTarget is null )
        {
            return;
        }

        _chromePreview?.ReleaseTarget( _chromeTarget );
        _chromeTarget.Dispose( );
        _chromeTarget = null;
        _chromePixels = [];
    }
}
