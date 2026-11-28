using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>The PDF made, or why it could not be.</summary>
public union PdfPrepared( byte[], WorkerNotice );

/// <summary>Scenes of a session snapshot as a PDF of a page each, on a worker; no overlay or owner-thread state enters it.</summary>
public static class PdfExportService
{
    /// <param name="rasterScale">Pixels per point for a page drawn as a picture, as for a scene with a redaction: the output's own.</param>
    public static PdfPrepared Prepare( Session snapshot, IReadOnlyList<PdfScene> pages, string title, float rasterScale,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, DateTimeOffset now, CancellationToken stop, InkColors? colors = null,
        PdfConfig? options = null, Action<int, int>? progress = null )
    {
        var prepared = PreparePages( snapshot, pages, assets, stop, options );
        if ( !prepared.TryGetOk( out var rendered, out var failure ) )
        {
            return failure;
        }

        var metadata = snapshot.Document.Assets;
        try
        {
            return DocumentPdf.Render( rendered, title, rasterScale, assets, id => metadata.GetValueOrDefault( id ), now,
                stop: stop, colors: colors, options: options is null ? null : PdfExportOptions.From( options ), progress: progress );
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException )
        {
            return new PdfRenderFailedNotice( error.Message );
        }
    }

    internal static Result<IReadOnlyList<PdfPage>, WorkerNotice> PreparePages( Session snapshot, IReadOnlyList<PdfScene> pages,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop, PdfConfig? options )
    {
        var metadata = snapshot.Document.Assets;
        var scenes = snapshot.Document.Scenes.ToDictionary( scene => scene.Id );
        var boards = options is { Labels: true }
            ? pages
                .Select( page => scenes.GetValueOrDefault( page.Scene ) )
                .OfType<Scene>( )
                .Select( scene => scene.Board )
                .Distinct( )
                .ToArray( )
            : [];

        var rendered = new List<PdfPage>( pages.Count );
        foreach ( var page in pages )
        {
            stop.ThrowIfCancellationRequested( );
            if ( !scenes.TryGetValue( page.Scene, out var scene ) )
            {
                return Result.Err<WorkerNotice>( new FixedWorkerNotice( WorkerNoticeId.ExportSceneGone ) );
            }

            // A page without its image would not be the scene; an export of several names the scene, as the rest are fine.
            if ( ExportPreparationService.MissingImage( scene, metadata, assets ) is { } missing )
            {
                return Result.Err( pages.Count == 1 ? missing : new SceneExportFailedNotice( scene.Name, missing ) );
            }

            rendered.Add( new( scene, snapshot.Document.BackdropOf( scene ), page.View )
            {
                LabelValues = options is { Labels: true } ? LabelValues( snapshot.Document, boards, pages.Count, scene, rendered.Count ) : null
            } );
        }

        return Result.Ok<IReadOnlyList<PdfPage>>( rendered );
    }

    private static IReadOnlyDictionary<string, string> LabelValues( Document document, BoardId[] exportedBoards, int count, Scene scene, int index )
    {
        var board = document.BoardOf( scene );
        var boardPages = document
            .PagesOf( board.Id )
            .ToArray( );

        string Number( int value ) => value.ToString( CultureInfo.InvariantCulture );

        return new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [ConfigTokens.ProtocolNames.BoardName] = board.Name,
            [ConfigTokens.ProtocolNames.PageName] = scene.Name,
            [ConfigTokens.ProtocolNames.AppBoard] = Number( document.Boards.IndexOf( board ) + 1 ),
            [ConfigTokens.ProtocolNames.AppBoards] = Number( document.Boards.Length ),
            [ConfigTokens.ProtocolNames.ExportBoard] = Number( Array.IndexOf( exportedBoards, board.Id ) + 1 ),
            [ConfigTokens.ProtocolNames.ExportBoards] = Number( exportedBoards.Length ),
            [LocalNames.Page] = Number( Array.FindIndex( boardPages, page => page.Id == scene.Id ) + 1 ),
            [LocalNames.Pages] = Number( boardPages.Length ),
            [ConfigTokens.ProtocolNames.DocumentPage] = Number( index + 1 ),
            [ConfigTokens.ProtocolNames.DocumentPages] = Number( count )
        };
    }
}

file static class LocalNames
{
    internal const string Page = "page";

    internal const string Pages = "pages";
}
