using Avalonia.Controls;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Dialogs that answer a PDF pick with a set path and count the picks; every other dialog is unexpected.</summary>
internal sealed class PdfDialogs : IPreviewDialogs, IPreviewPdfPicker
{
    internal string? Path { get; init; }

    internal int Calls { get; private set; }

    public Task<string?> OpenPdfAsync( Window owner )
    {
        Calls++;

        return Task.FromResult( Path );
    }

    public Task<string?> OpenDrawingAsync( Window owner ) => throw new InvalidOperationException( );

    public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => throw new InvalidOperationException( );

    public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => throw new InvalidOperationException( );
}
