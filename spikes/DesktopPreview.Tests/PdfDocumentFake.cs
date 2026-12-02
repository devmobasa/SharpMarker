using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>A PDF document whose pages, lock and failures a test sets.</summary>
internal sealed class PdfDocumentFake : IPreviewPdfDocument
{
    internal byte[] Png { get; } = TestImages.Png( );

    internal bool Disposed { get; private set; }

    internal int Rendered { get; private set; }

    internal int Dpi { get; private set; }

    internal int RenderThread { get; private set; }

    internal bool DamageSecond { get; init; }

    internal bool CorruptSecondPng { get; init; }

    internal Action<CancellationToken>? Rendering { get; init; }

    public bool IsUnlocked { get; init; } = true;

    public int PageCount => 3;

    public byte[] RenderPage( int number, int dpi, CancellationToken stop )
    {
        Rendering?.Invoke( stop );
        Rendered++;
        Dpi = dpi;
        RenderThread = Environment.CurrentManagedThreadId;
        if ( DamageSecond && number == 2 )
        {
            throw new InvalidDataException( "The PDF page could not be read." );
        }

        return CorruptSecondPng && number == 2 ? [] : Png;
    }

    public void Dispose( ) => Disposed = true;
}
